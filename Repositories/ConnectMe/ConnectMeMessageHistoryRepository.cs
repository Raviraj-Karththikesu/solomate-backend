using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.DTOs.ConnectMe;
using Solo_Mate_backend.Services.ConnectMe.Validation;

namespace Solo_Mate_backend.Repositories.ConnectMe;

/// <summary>
/// Actor-scoped persistent message history.
///
/// Uses sequence-based pagination, personal visibility
/// restrictions and redacted global-deletion tombstones.
///
/// No runtime registration or external storage access.
/// </summary>
public sealed class ConnectMeMessageHistoryRepository
{
    private readonly AppDbContext _db;
    private readonly ConnectMeMessageRepository _messages;

    private static readonly JsonSerializerOptions JsonOptions =
        new(JsonSerializerDefaults.Web);

    public ConnectMeMessageHistoryRepository(AppDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));

        _messages = new ConnectMeMessageRepository(db);
    }

    private sealed record HistoryCursor(
        int Version,
        Guid ActorId,
        Guid ConnectionId,
        long Boundary,
        long UpperBound,
        bool Forward);

    private static string EncodeCursor(HistoryCursor cursor)
    {
        return Convert.ToBase64String(
            JsonSerializer.SerializeToUtf8Bytes(
                cursor, JsonOptions));
    }

    private static HistoryCursor DecodeCursor(
        string value,
        Guid actorId,
        Guid connectionId)
    {
        if (string.IsNullOrWhiteSpace(value) ||
            value.Length > 1024)
        {
            throw new ValidationException(
                "Invalid message history cursor.");
        }

        HistoryCursor? cursor;

        try
        {
            cursor = JsonSerializer
                .Deserialize<HistoryCursor>(
                    Convert.FromBase64String(value),
                    JsonOptions);
        }
        catch (Exception ex)
            when (ex is FormatException or JsonException)
        {
            throw new ValidationException(
                "Invalid message history cursor.");
        }

        if (cursor is null ||
            cursor.Version != 1 ||
            cursor.ActorId != actorId ||
            cursor.ConnectionId != connectionId ||
            cursor.Boundary <= 0 ||
            cursor.UpperBound < cursor.Boundary)
        {
            throw new ValidationException(
                "Invalid message history cursor.");
        }

        return cursor;
    }

    public async Task<MessageHistoryPageDto>
        GetMessageHistoryAsync(
            Guid actorId,
            Guid connectionId,
            MessageHistoryRequestDto request,
            CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        ConnectMeValidator.ValidateId(
            actorId, nameof(actorId));

        ConnectMeValidator.ValidateId(
            connectionId, nameof(connectionId));

        ConnectMeValidator.ValidatePagination(
            request.Limit);

        if (request.AfterSequence < 0)
        {
            throw new ValidationException(
                "Invalid message sequence.");
        }

        if (request.Cursor is not null &&
            request.AfterSequence.HasValue)
        {
            throw new ValidationException(
                "Cursor and AfterSequence cannot be combined.");
        }

        // Reuse an existing transaction only when it
        // provides the required isolation guarantee.

        var existing = _db.Database.CurrentTransaction;

        if (existing is not null)
        {
            if (Microsoft.EntityFrameworkCore.Storage
                .DbContextTransactionExtensions
                .GetDbTransaction(existing)
                .IsolationLevel != IsolationLevel.Serializable)
            {
                throw new InvalidOperationException(
                    "Serializable read isolation is required.");
            }

            return await ReadHistoryAsync(
                actorId, connectionId,
                request, cancellationToken);
        }

        await using var transaction =
            await _db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        var result = await ReadHistoryAsync(
            actorId, connectionId,
            request, cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return result;
    }

    private async Task<MessageHistoryPageDto>
        ReadHistoryAsync(
            Guid actorId,
            Guid connectionId,
            MessageHistoryRequestDto request,
            CancellationToken cancellationToken)
    {
        var connection = await _db.Connections
            .AsNoTracking()
            .Where(connection =>
                connection.ConnectionId == connectionId &&

                (connection.UserLowId == actorId ||
                 connection.UserHighId == actorId) &&

                _db.Users.Any(user =>
                    user.UserId == actorId &&
                    user.IsActive &&
                    user.Role == UserRole.Traveler) &&

                !_db.Blocks.Any(block =>
                    (block.BlockerId == connection.UserLowId &&
                     block.BlockedId == connection.UserHighId)
                    ||
                    (block.BlockerId == connection.UserHighId &&
                     block.BlockedId == connection.UserLowId)))
            .SingleOrDefaultAsync(cancellationToken);

        if (connection is null)
        {
            throw new UnauthorizedAccessException(
                "Conversation history access denied.");
        }

        Guid otherUserId =
            connection.UserLowId == actorId
                ? connection.UserHighId
                : connection.UserLowId;

        long cutoff = await _db.ConversationPreferences
            .AsNoTracking()
            .Where(preference =>
                preference.ConnectionId == connectionId &&
                preference.UserId == actorId)
            .Select(preference =>
                (long?)preference.LastClearedSequence)
            .SingleOrDefaultAsync(cancellationToken) ?? 0L;

        HistoryCursor? cursor = request.Cursor is null
            ? null
            : DecodeCursor(
                request.Cursor, actorId, connectionId);

        bool forward = cursor?.Forward ??
            request.AfterSequence.HasValue;

        long upperBound = cursor?.UpperBound ??
            connection.LastMessageSequence;

        if (upperBound > connection.LastMessageSequence)
        {
            throw new ValidationException(
                "Invalid message history boundary.");
        }

        long boundary = cursor?.Boundary ??
            request.AfterSequence ?? 0L;

        var query = _db.Messages
            .AsNoTracking()
            .Where(message =>
                message.ConnectionId == connectionId &&
                message.Sequence > cutoff &&
                message.Sequence <= upperBound &&

                (message.SenderId == actorId ||
                 message.SenderId == otherUserId) &&

                !_db.MessageVisibilities.Any(visibility =>
                    visibility.MessageId == message.MessageId &&
                    visibility.UserId == actorId));

        // Do not exclude global tombstones here.
        // They are redacted during DTO projection.

        if (forward)
        {
            query = query.Where(message =>
                message.Sequence > boundary);
        }
        else if (cursor is not null)
        {
            query = query.Where(message =>
                message.Sequence < boundary);
        }

        var ordered = forward
            ? query.OrderBy(message => message.Sequence)
            : query.OrderByDescending(message => message.Sequence);

        var rows = await ordered
            .Take(request.Limit + 1)
            .ToListAsync(cancellationToken);

        bool hasMore = rows.Count > request.Limit;

        if (hasMore)
            rows.RemoveAt(rows.Count - 1);

        if (rows.Count == 0)
        {
            return new MessageHistoryPageDto
            {
                Messages = Array.Empty<MessageResponseDto>(),
                HasMore = false,
                NextCursor = null
            };
        }

        Guid[] liveMessageIds = rows
            .Where(message =>
                message.DeletedForEveryoneAt == null)
            .Select(message => message.MessageId)
            .ToArray();

        var attachments = await _db.Attachments
            .AsNoTracking()
            .Where(attachment =>
                attachment.ConnectionId == connectionId &&
                attachment.MessageId.HasValue &&
                liveMessageIds.Contains(
                    attachment.MessageId.Value) &&
                attachment.Status == "Ready" &&
                attachment.RevokedAt == null)
            .OrderBy(attachment => attachment.CreatedAt)
            .ThenBy(attachment => attachment.AttachmentId)
            .Select(attachment => new
            {
                attachment.MessageId,

                Metadata = new MessageAttachmentDto
                {
                    AttachmentId = attachment.AttachmentId,
                    OriginalName = attachment.OriginalName,
                    MimeType = attachment.MimeType,
                    SizeBytes = attachment.SizeBytes,
                    Status = attachment.Status
                }
            })
            .ToListAsync(cancellationToken);

        var attachmentsByMessage = attachments
            .ToLookup(item => item.MessageId!.Value);

        var receipts = await (
            from receipt in _db.MessageReceipts.AsNoTracking()
            join message in _db.Messages.AsNoTracking()
                on receipt.MessageId equals message.MessageId
            where liveMessageIds.Contains(message.MessageId)
                && message.ConnectionId == connectionId
                && receipt.RecipientId ==
                    (message.SenderId == actorId
                        ? otherUserId
                        : actorId)
            select receipt
        ).ToListAsync(cancellationToken);

        var receiptsByMessage = receipts
            .ToDictionary(receipt => receipt.MessageId);

        Guid[] replyIds = rows
            .Where(message =>
                message.DeletedForEveryoneAt == null &&
                message.ReplyToMessageId.HasValue)
            .Select(message => message.ReplyToMessageId!.Value)
            .Distinct()
            .ToArray();

        var visibleReplyIds = await _messages
            .VisibleMessages(actorId)
            .Where(message =>
                message.ConnectionId == connectionId &&
                replyIds.Contains(message.MessageId))
            .Select(message => message.MessageId)
            .ToListAsync(cancellationToken);

        var visibleReplies = visibleReplyIds.ToHashSet();

        var output = new List<MessageResponseDto>();

        foreach (var message in rows)
        {
            bool deleted =
                message.DeletedForEveryoneAt.HasValue;

            receiptsByMessage.TryGetValue(
                message.MessageId, out var receipt);

            output.Add(new MessageResponseDto
            {
                MessageId = message.MessageId,
                ConnectionId = message.ConnectionId,
                SenderId = message.SenderId,

                ClientMessageId = message.SenderId == actorId
                    ? message.ClientMessageId
                    : Guid.Empty,

                Sequence = message.Sequence,
                Kind = message.Kind,

                Text = deleted ? null : message.Text,

                Attachments = deleted
                    ? new List<MessageAttachmentDto>()
                    : attachmentsByMessage[message.MessageId]
                        .Select(item => item.Metadata)
                        .ToList(),

                Location = !deleted &&
                    message.Kind == "Location"
                        ? ReadPayload<LocationPayloadDto>(
                            message.PayloadJson)
                        : null,

                Contact = !deleted &&
                    message.Kind == "Contact"
                        ? ReadPayload<ContactPayloadDto>(
                            message.PayloadJson)
                        : null,

                ReplyToMessageId =
                    !deleted &&
                    message.ReplyToMessageId.HasValue &&
                    visibleReplies.Contains(
                        message.ReplyToMessageId.Value)
                            ? message.ReplyToMessageId
                            : null,

                SentAt = message.SentAt.UtcDateTime,

                DeliveredAt = deleted
                    ? null
                    : receipt?.DeliveredAt?.UtcDateTime,

                ReadAt = deleted
                    ? null
                    : receipt?.ReadAt?.UtcDateTime,

                EditedAt = deleted
                    ? null
                    : message.EditedAt?.UtcDateTime,

                IsDeleted = deleted,

                Version = message.RowVersion.ToArray(),

                IsForwarded = !deleted &&
                    message.IsForwarded
            });
        }

        string? nextCursor = hasMore
            ? EncodeCursor(new HistoryCursor(
                1,
                actorId,
                connectionId,
                rows[^1].Sequence,
                upperBound,
                forward))
            : null;

        return new MessageHistoryPageDto
        {
            Messages = output,
            HasMore = hasMore,
            NextCursor = nextCursor
        };
    }

    private static T ReadPayload<T>(string? json)
        where T : class
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidOperationException(
                "Stored message payload is unavailable.");
        }

        try
        {
            return JsonSerializer.Deserialize<T>(
                json, JsonOptions)
                ?? throw new InvalidOperationException(
                    "Stored message payload is invalid.");
        }
        catch (JsonException)
        {
            throw new InvalidOperationException(
                "Stored message payload is invalid.");
        }
    }
}
