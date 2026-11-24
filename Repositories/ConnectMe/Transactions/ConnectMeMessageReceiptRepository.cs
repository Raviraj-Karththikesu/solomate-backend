using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Services.ConnectMe.Policies;
using Solo_Mate_backend.Services.ConnectMe.Validation;

namespace Solo_Mate_backend.Repositories.ConnectMe.Transactions;

/// <summary>
/// Transactional delivered and read acknowledgements.
/// No automatic acknowledgement, external publication,
/// preference creation or runtime registration.
/// Actor identity must originate from authenticated context.
/// </summary>
public sealed class ConnectMeMessageReceiptRepository
{
    private readonly AppDbContext _db;
    private readonly ConnectMeTransactionExecutor _transaction;
    private readonly ConnectMeCoreRepository _authorization;
    private readonly ConnectMeMessageRepository _messages;
    private readonly MessageReceiptPolicy _policy;

    public ConnectMeMessageReceiptRepository(
        AppDbContext db)
    {
        _db = db ??
            throw new ArgumentNullException(nameof(db));

        _transaction =
            new ConnectMeTransactionExecutor(db);

        _authorization =
            new ConnectMeCoreRepository(db);

        _messages =
            new ConnectMeMessageRepository(db);

        _policy = new MessageReceiptPolicy(
            _messages, _authorization);
    }

    private async Task<Connection> LockConnectionAsync(
        Guid actorId,
        Guid connectionId,
        CancellationToken cancellationToken)
    {
        _transaction.RequireActiveTransaction();

        ConnectMeValidator.ValidateId(
            actorId, nameof(actorId));

        ConnectMeValidator.ValidateId(
            connectionId, nameof(connectionId));

        if (!await _authorization.IsActiveTravelerAsync(
                actorId, cancellationToken))
        {
            throw new UnauthorizedAccessException(
                "An active traveler account is required.");
        }

        var connection = await _db.Connections
            .FromSqlInterpolated(
                $@"SELECT *
                   FROM [Connections]
                       WITH (UPDLOCK, HOLDLOCK)
                   WHERE [ConnectionId] = {connectionId}")
            .AsTracking()
            .Where(item =>
                item.UserLowId == actorId ||
                item.UserHighId == actorId)
            .SingleOrDefaultAsync(cancellationToken);

        if (connection is null)
        {
            throw new UnauthorizedAccessException(
                "Conversation access denied.");
        }

        Guid otherId =
            connection.UserLowId == actorId
                ? connection.UserHighId
                : connection.UserLowId;

        bool otherActive =
            await _authorization.IsActiveTravelerAsync(
                otherId, cancellationToken);

        bool blocked =
            await _authorization.HasBlockBetweenUsersAsync(
                actorId, otherId, cancellationToken);

        ChatAccessValidator.ValidateMessagingAccess(
            actorId,
            connection.UserLowId,
            connection.UserHighId,
            connection.Status == "Active",
            blocked,
            true,
            otherActive);

        return connection;
    }

    private void AddReceiptChange(
        Connection connection,
        Message message,
        DateTimeOffset timestamp)
    {
        _transaction.RequireActiveTransaction();

        if (connection.LastChangeSequence < 0 ||
            connection.LastChangeSequence == long.MaxValue)
        {
            throw new InvalidOperationException(
                "Conversation change sequence is unavailable.");
        }

        connection.LastChangeSequence =
            checked(connection.LastChangeSequence + 1);

        _db.ChangeFeeds.Add(new ChangeFeed
        {
            ConnectionId = connection.ConnectionId,
            ChangeSequence =
                connection.LastChangeSequence,
            EventType = "RefreshRequired",
            MessageId = message.MessageId,
            AudienceUserId = null,
            PayloadJson = null,
            CreatedAt = timestamp
        });
    }

    private async Task<bool> ApplyReceiptAsync(
        Guid actorId,
        Connection connection,
        Message message,
        bool markRead,
        CancellationToken cancellationToken)
    {
        _transaction.RequireActiveTransaction();

        Guid otherId =
            connection.UserLowId == actorId
                ? connection.UserHighId
                : connection.UserLowId;

        if (message.SenderId != otherId ||
            message.ConnectionId != connection.ConnectionId ||
            message.Sequence <= 0 ||
            message.Sequence > connection.LastMessageSequence ||
            message.DeletedForEveryoneAt.HasValue)
        {
            throw new ValidationException(
                "Receipt message is unavailable.");
        }

        MessageReceiptValidator.ValidateReceiptOwnership(
            actorId, message.SenderId, actorId);

        var receipt = await _db.MessageReceipts
            .SingleOrDefaultAsync(item =>
                item.MessageId == message.MessageId &&
                item.RecipientId == actorId,
                cancellationToken);

        if (receipt is not null &&
            (receipt.DeliveredAt < message.SentAt ||
             (receipt.ReadAt.HasValue &&
              (!receipt.DeliveredAt.HasValue ||
               receipt.ReadAt < receipt.DeliveredAt))))
        {
            throw new InvalidOperationException(
                "Stored receipt metadata is invalid.");
        }

        var now = DateTimeOffset.UtcNow;

        if (now < message.SentAt)
            now = message.SentAt;

        bool changed = false;

        if (receipt is null)
        {
            receipt = new MessageReceipt
            {
                MessageId = message.MessageId,
                RecipientId = actorId
            };

            _db.MessageReceipts.Add(receipt);
        }

        if (!receipt.DeliveredAt.HasValue)
        {
            receipt.DeliveredAt = now;
            changed = true;
        }

        if (markRead && !receipt.ReadAt.HasValue)
        {
            var deliveredAt = receipt.DeliveredAt ??
                throw new InvalidOperationException(
                    "Delivery timestamp is unavailable.");

            receipt.ReadAt =
                now >= deliveredAt
                    ? now
                    : deliveredAt;

            changed = true;
        }

        if (changed)
        {
            AddReceiptChange(
                connection,
                message,
                receipt.ReadAt ??
                    receipt.DeliveredAt ??
                    now);
        }

        return changed;
    }

    public async Task MarkDeliveredAsync(
        Guid actorId,
        Guid messageId,
        CancellationToken cancellationToken = default)
    {
        ConnectMeValidator.ValidateId(
            actorId, nameof(actorId));

        ConnectMeValidator.ValidateId(
            messageId, nameof(messageId));

        cancellationToken.ThrowIfCancellationRequested();

        if (_db.Database.CurrentTransaction is not null ||
            System.Transactions.Transaction.Current is not null ||
            _db.ChangeTracker.HasChanges())
        {
            throw new InvalidOperationException(
                "Independent transaction ownership is required.");
        }

        // Routing hint only. Authorization is repeated
        // inside the serializable transaction.
        Guid? connectionHint = await _db.Messages
            .AsNoTracking()
            .Where(message =>
                message.MessageId == messageId &&
                _db.Connections.Any(connection =>
                    connection.ConnectionId ==
                        message.ConnectionId &&
                    (connection.UserLowId == actorId ||
                     connection.UserHighId == actorId)))
            .Select(message => (Guid?)message.ConnectionId)
            .SingleOrDefaultAsync(cancellationToken);

        await _transaction.ExecuteAsync(async ct =>
        {
            if (!await _authorization.IsActiveTravelerAsync(
                    actorId, ct) ||
                !connectionHint.HasValue)
            {
                throw new UnauthorizedAccessException(
                    "Receipt access denied.");
            }

            var connection =
                await LockConnectionAsync(
                    actorId, connectionHint.Value, ct);

            await _policy.ValidateReceiptAccessAsync(
                actorId,
                connection.ConnectionId,
                messageId,
                ct);

            var message = await _messages
                .VisibleMessages(actorId)
                .SingleOrDefaultAsync(item =>
                    item.MessageId == messageId &&
                    item.ConnectionId ==
                        connection.ConnectionId,
                    ct);

            if (message is null)
            {
                throw new ValidationException(
                    "Receipt message is unavailable.");
            }

            return await ApplyReceiptAsync(
                actorId,
                connection,
                message,
                false,
                ct);

        }, cancellationToken);
    }

    public async Task MarkReadAsync(
        Guid actorId,
        Guid connectionId,
        long throughSequence,
        CancellationToken cancellationToken = default)
    {
        ConnectMeValidator.ValidateId(
            actorId, nameof(actorId));

        ConnectMeValidator.ValidateId(
            connectionId, nameof(connectionId));

        if (throughSequence <= 0)
        {
            throw new ValidationException(
                "A valid message sequence is required.");
        }

        await _transaction.ExecuteAsync(async ct =>
        {
            var connection =
                await LockConnectionAsync(
                    actorId, connectionId, ct);

            if (throughSequence >
                connection.LastMessageSequence)
            {
                throw new ValidationException(
                    "Read sequence exceeds conversation boundary.");
            }

            Guid otherId =
                connection.UserLowId == actorId
                    ? connection.UserHighId
                    : connection.UserLowId;

            // Only currently visible incoming messages.
            // Never acknowledge own or hidden content.
            var messages = await _messages
                .VisibleMessages(actorId)
                .Where(message =>
                    message.ConnectionId == connectionId &&
                    message.SenderId == otherId &&
                    message.Sequence <= throughSequence)
                .OrderBy(message => message.Sequence)
                .ToListAsync(ct);

            foreach (var message in messages)
            {
                await ApplyReceiptAsync(
                    actorId,
                    connection,
                    message,
                    true,
                    ct);
            }

            return true;

        }, cancellationToken);
    }
}
