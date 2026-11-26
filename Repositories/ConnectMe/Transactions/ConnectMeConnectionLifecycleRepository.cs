using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.DTOs.ConnectMe;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Repositories.Notifications;
using Solo_Mate_backend.Services.ConnectMe.Policies;
using Solo_Mate_backend.Services.ConnectMe.Validation;

namespace Solo_Mate_backend.Repositories.ConnectMe.Transactions;

/// <summary>
/// Checkpoint C1 transactional persistence implementation.
/// Runtime registration and complete interface composition
/// remain deferred.
///
/// All actor identities must originate from authenticated
/// server context.
/// </summary>
public sealed class ConnectMeConnectionLifecycleRepository
{
    private readonly AppDbContext _db;
    private readonly bool _notificationProducerEnabled;
    private readonly ConnectMeTransactionExecutor _transaction;
    private readonly ConnectMeCoreRepository _authorization;
    private readonly ConnectionRequestPolicy _requestPolicy;
    private readonly ConnectMeBlockLifecycleRepository _pairLock;

    public ConnectMeConnectionLifecycleRepository(
        AppDbContext db,
        bool notificationProducerEnabled = false)
    {
        _db = db ??
            throw new ArgumentNullException(nameof(db));

        _notificationProducerEnabled = notificationProducerEnabled;
        _transaction = new ConnectMeTransactionExecutor(db);
        _authorization = new ConnectMeCoreRepository(db);
        _pairLock = new ConnectMeBlockLifecycleRepository(db);
        _requestPolicy = new ConnectionRequestPolicy(
            _authorization);
    }

    private async Task RequireActiveActorAsync(
        Guid actorId,
        CancellationToken cancellationToken)
    {
        _transaction.RequireActiveTransaction();

        ConnectMeValidator.ValidateId(
            actorId, nameof(actorId));

        if (!await _authorization.IsActiveTravelerAsync(
                actorId, cancellationToken))
        {
            throw new UnauthorizedAccessException(
                "An active traveler account is required.");
        }
    }

    private async Task RequireAvailablePairAsync(
        Guid firstUserId,
        Guid secondUserId,
        CancellationToken cancellationToken)
    {
        _transaction.RequireActiveTransaction();

        if (!await _authorization.IsActiveTravelerAsync(
                firstUserId, cancellationToken) ||
            !await _authorization.IsActiveTravelerAsync(
                secondUserId, cancellationToken) ||
            await _authorization.HasBlockBetweenUsersAsync(
                firstUserId,
                secondUserId,
                cancellationToken))
        {
            throw new ValidationException(
                "This traveler is unavailable.");
        }
    }

    private async Task EnsureNoExistingConnectionAsync(
        Guid firstUserId,
        Guid secondUserId,
        CancellationToken cancellationToken)
    {
        var pair = CanonicalTravelerPair.Order(
            firstUserId, secondUserId);

        var existing = await _db.Connections
            .AsNoTracking()
            .Where(item =>
                item.UserLowId == pair.UserLowId &&
                item.UserHighId == pair.UserHighId)
            .Select(item => item.Status)
            .SingleOrDefaultAsync(cancellationToken);

        if (existing is not null)
        {
            throw new ValidationException(
                existing == "Active"
                    ? "You are already connected."
                    : "Reconnection is not currently available.");
        }
    }

    private async Task<ConnectionRequestResponseDto>
        MapRequestAsync(
            ConnectionRequest request,
            CancellationToken cancellationToken)
    {
        var senderName = await _db.Set<Profile>()
            .AsNoTracking()
            .Where(profile =>
                profile.UserId == request.SenderId)
            .Select(profile => profile.DisplayName)
            .SingleOrDefaultAsync(cancellationToken);

        var recipientName = await _db.Set<Profile>()
            .AsNoTracking()
            .Where(profile =>
                profile.UserId == request.RecipientId)
            .Select(profile => profile.DisplayName)
            .SingleOrDefaultAsync(cancellationToken);

        ConnectMeValidator.ValidateVersion(
            request.RowVersion);

        return new ConnectionRequestResponseDto
        {
            RequestId = request.RequestId,
            SenderId = request.SenderId,
            RecipientId = request.RecipientId,
            SenderName = senderName ?? string.Empty,
            RecipientName = recipientName ?? string.Empty,
            Status = request.Status,
            CreatedAt = request.CreatedAt.UtcDateTime,
            RespondedAt = request.RespondedAt?.UtcDateTime,
            Version = request.RowVersion.ToArray()
        };
    }

    public Task<ConnectionRequestResponseDto>
        CreateConnectionRequestAsync(
            Guid actorId,
            Guid recipientId,
            CancellationToken cancellationToken = default)
    {
        return _transaction.ExecuteAsync(async ct =>
        {
            ConnectMeValidator.ValidateDifferentUsers(
                actorId, recipientId);

            await _pairLock.LockPairAsync(
                actorId, recipientId, ct);

            await RequireActiveActorAsync(actorId, ct);

            await _requestPolicy.ValidateSendRequestAsync(
                actorId, recipientId, ct);

            await EnsureNoExistingConnectionAsync(
                actorId, recipientId, ct);

            var request = new ConnectionRequest
            {
                SenderId = actorId,
                RecipientId = recipientId,
                Status = "Pending",
                CreatedAt = DateTimeOffset.UtcNow,
                RespondedAt = null
            };

            _db.ConnectionRequests.Add(request);
            if (_notificationProducerEnabled)
            {
                ConnectMeNotificationProducer.StageRequested(_db, request);
            }

            // Flush inside the owned transaction to retrieve
            // the real SQL-generated rowversion.
            await _db.SaveChangesAsync(ct);

            return await MapRequestAsync(request, ct);

        }, cancellationToken);
    }

    private async Task<(Guid SenderId, Guid RecipientId)>
        ResolveRequestPairAsync(
            Guid actorId,
            Guid requestId,
            string transition,
            CancellationToken cancellationToken)
    {
        ConnectMeValidator.ValidateId(
            actorId, nameof(actorId));

        ConnectMeValidator.ValidateId(
            requestId, nameof(requestId));

        cancellationToken.ThrowIfCancellationRequested();

        if (_db.Database.CurrentTransaction is not null ||
            System.Transactions.Transaction.Current is not null ||
            _db.ChangeTracker.HasChanges())
        {
            throw new InvalidOperationException(
                "Independent transaction ownership is required.");
        }

        // Immutable routing information only.
        // Do not acquire a serializable request-row lock
        // before the canonical pair application lock.

        var query = _db.ConnectionRequests
            .AsNoTracking()
            .Where(request => request.RequestId == requestId);

        query = transition == "Cancelled"
            ? query.Where(request =>
                request.SenderId == actorId)
            : query.Where(request =>
                request.RecipientId == actorId);

        var pair = await query
            .Select(request => new
            {
                request.SenderId,
                request.RecipientId
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (pair is null)
        {
            throw new UnauthorizedAccessException(
                "Connection request is unavailable.");
        }

        return (pair.SenderId, pair.RecipientId);
    }

    private async Task<ConnectionRequest> LoadPendingAsync(
        Guid actorId,
        Guid requestId,
        byte[] expectedVersion,
        string transition,
        CancellationToken cancellationToken)
    {
        await RequireActiveActorAsync(
            actorId, cancellationToken);

        ConnectMeValidator.ValidateId(
            requestId, nameof(requestId));

        ConnectMeValidator.ValidateVersion(expectedVersion);

        // Acquire an update lock before reading mutation state.
        // Concurrent accept, decline and cancel operations
        // must serialize against the same request row.
        //
        // The lock is owned by the current serializable
        // transaction and is released at commit or rollback.
        //
        // FromSqlInterpolated parameterizes requestId.
        _transaction.RequireActiveTransaction();

        var query = _db.ConnectionRequests
            .FromSqlInterpolated(
                $@"SELECT *
                   FROM [ConnectionRequests]
                       WITH (UPDLOCK, HOLDLOCK)
                   WHERE [RequestId] = {requestId}")
            .AsTracking()
            .Where(request => request.RequestId == requestId);

        // Apply actor authorization before returning
        // request state or concurrency information.
        query = transition == "Cancelled"
            ? query.Where(request =>
                request.SenderId == actorId)
            : query.Where(request =>
                request.RecipientId == actorId);

        var request = await query.SingleOrDefaultAsync(
            cancellationToken);

        if (request is null)
        {
            throw new UnauthorizedAccessException(
                "Connection request is unavailable.");
        }

        await RequireAvailablePairAsync(
            request.SenderId,
            request.RecipientId,
            cancellationToken);

        if (!request.RowVersion.AsSpan()
            .SequenceEqual(expectedVersion))
        {
            throw new DbUpdateConcurrencyException(
                "Connection request has changed.");
        }

        switch (transition)
        {
            case "Accepted":
                ConnectionRequestValidator.ValidateAccept(
                    actorId,
                    request.RecipientId,
                    request.Status,
                    expectedVersion);
                break;

            case "Declined":
                ConnectionRequestValidator.ValidateDecline(
                    actorId,
                    request.RecipientId,
                    request.Status,
                    expectedVersion);
                break;

            case "Cancelled":
                ConnectionRequestValidator.ValidateCancel(
                    actorId,
                    request.SenderId,
                    request.Status,
                    expectedVersion);
                break;

            default:
                throw new InvalidOperationException(
                    "Unsupported connection transition.");
        }

        _db.Entry(request)
            .Property(item => item.RowVersion)
            .OriginalValue = expectedVersion.ToArray();

        return request;
    }

    private static DateTimeOffset ResponseTime(
        ConnectionRequest request)
    {
        var now = DateTimeOffset.UtcNow;

        return now >= request.CreatedAt
            ? now
            : request.CreatedAt;
    }

    public async Task<AcceptConnectionRequestResponseDto>
        AcceptRequestAsync(
            Guid actorId,
            Guid requestId,
            byte[] expectedVersion,
            CancellationToken cancellationToken = default)
    {
        var version = expectedVersion?.ToArray();

        ConnectMeValidator.ValidateVersion(version!);

        var routing = await ResolveRequestPairAsync(
            actorId, requestId, "Accepted", cancellationToken);

        return await _transaction.ExecuteAsync(async ct =>
        {
            await _pairLock.LockPairAsync(
                routing.SenderId, routing.RecipientId, ct);

            var request = await LoadPendingAsync(
                actorId,
                requestId,
                version!,
                "Accepted",
                ct);

            if (request.SenderId != routing.SenderId ||
                request.RecipientId != routing.RecipientId)
            {
                throw new UnauthorizedAccessException(
                    "Connection request is unavailable.");
            }

            await EnsureNoExistingConnectionAsync(
                request.SenderId,
                request.RecipientId,
                ct);

            var pair = CanonicalTravelerPair.Order(
                request.SenderId,
                request.RecipientId);

            var timestamp = ResponseTime(request);

            request.Status = "Accepted";
            request.RespondedAt = timestamp;

            var connection = new Connection
            {
                UserLowId = pair.UserLowId,
                UserHighId = pair.UserHighId,
                AcceptedRequestId = request.RequestId,
                Status = "Active",
                CreatedAt = timestamp,
                LastMessageSequence = 0,
                LastChangeSequence = 0
            };

            _db.Connections.Add(connection);
            if (_notificationProducerEnabled)
            {
                ConnectMeNotificationProducer.StageAccepted(_db, request, connection);
            }

            // Request transition and connection insertion
            // share one serializable transaction.
            await _db.SaveChangesAsync(ct);

            return new AcceptConnectionRequestResponseDto
            {
                Request = await MapRequestAsync(request, ct),
                ConnectionId = connection.ConnectionId
            };

        }, cancellationToken);
    }

    private async Task<ConnectionRequestResponseDto>
        CompleteRequestAsync(
            Guid actorId,
            Guid requestId,
            byte[] expectedVersion,
            string transition,
            CancellationToken cancellationToken)
    {
        var version = expectedVersion?.ToArray();

        ConnectMeValidator.ValidateVersion(version!);

        var routing = await ResolveRequestPairAsync(
            actorId, requestId, transition, cancellationToken);

        return await _transaction.ExecuteAsync(async ct =>
        {
            await _pairLock.LockPairAsync(
                routing.SenderId, routing.RecipientId, ct);

            var request = await LoadPendingAsync(
                actorId,
                requestId,
                version!,
                transition,
                ct);

            if (request.SenderId != routing.SenderId ||
                request.RecipientId != routing.RecipientId)
            {
                throw new UnauthorizedAccessException(
                    "Connection request is unavailable.");
            }

            request.Status = transition;
            request.RespondedAt = ResponseTime(request);

            await _db.SaveChangesAsync(ct);

            return await MapRequestAsync(request, ct);

        }, cancellationToken);
    }

    public Task<ConnectionRequestResponseDto>
        DeclineRequestAsync(
            Guid actorId,
            Guid requestId,
            byte[] expectedVersion,
            CancellationToken cancellationToken = default)
    {
        return CompleteRequestAsync(
            actorId,
            requestId,
            expectedVersion,
            "Declined",
            cancellationToken);
    }

    public Task<ConnectionRequestResponseDto>
        CancelRequestAsync(
            Guid actorId,
            Guid requestId,
            byte[] expectedVersion,
            CancellationToken cancellationToken = default)
    {
        return CompleteRequestAsync(
            actorId,
            requestId,
            expectedVersion,
            "Cancelled",
            cancellationToken);
    }

    public async Task DisconnectAsync(
        Guid actorId,
        Guid connectionId,
        CancellationToken cancellationToken = default)
    {
        await _transaction.ExecuteAsync(async ct =>
        {
            await RequireActiveActorAsync(actorId, ct);

            ConnectMeValidator.ValidateId(
                connectionId, nameof(connectionId));

            var connection = await _db.Connections
                .SingleOrDefaultAsync(
                    item =>
                        item.ConnectionId == connectionId &&
                        (item.UserLowId == actorId ||
                         item.UserHighId == actorId),
                    ct);

            if (connection is null)
            {
                throw new UnauthorizedAccessException(
                    "Connection is unavailable.");
            }

            if (connection.Status == "Disconnected")
            {
                // Idempotent repeated disconnection.
                return true;
            }

            if (connection.Status != "Active")
            {
                throw new InvalidOperationException(
                    "Invalid connection lifecycle state.");
            }

            connection.Status = "Disconnected";

            // No history deletion, automatic unblock,
            // preference creation or external publication.
            return true;

        }, cancellationToken);
    }
}
