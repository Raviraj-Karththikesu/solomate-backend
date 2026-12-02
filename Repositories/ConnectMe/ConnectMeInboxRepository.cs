using Solo_Mate_backend.Services.ConnectMe.Security;
using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.DTOs.ConnectMe;
using Solo_Mate_backend.Services.ConnectMe.Validation;

namespace Solo_Mate_backend.Repositories.ConnectMe;

/// <summary>
/// Actor-scoped persistent chat inbox.
/// Blocked relationships retain metadata but do not
/// expose message previews or unread message counts.
/// Runtime registration remains deferred.
/// </summary>
public sealed class ConnectMeInboxRepository
{
    private readonly AppDbContext _db;
    private readonly ConnectMeCursorProtector _cursorProtector;
    private readonly ConnectMeCoreRepository _core;

    public ConnectMeInboxRepository(
        AppDbContext db,
        ConnectMeCursorProtector cursorProtector)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _cursorProtector = cursorProtector ??
            throw new ArgumentNullException(nameof(cursorProtector));
        _core = new ConnectMeCoreRepository(db);
    }

    private sealed record InboxCursor(
        int Version,
        Guid ActorId,
        bool? IsArchived,
        bool IsPinned,
        DateTime ActivityAt,
        Guid ConnectionId);

    private string Encode(InboxCursor cursor)
    {
        return _cursorProtector.Protect(
            "chat-inbox",
            cursor.ActorId,
            null,
            JsonSerializer.Serialize(cursor));
    }

    private InboxCursor Decode(
        string value,
        Guid actorId,
        bool? archived)
    {
        if (string.IsNullOrWhiteSpace(value) ||
            value.Length > 4096)
        {
            throw new ValidationException(
                "Invalid inbox cursor.");
        }

        InboxCursor? cursor;

        try
        {
            string payload = _cursorProtector.Unprotect(
                value, "chat-inbox", actorId, null);

            cursor = JsonSerializer
                .Deserialize<InboxCursor>(payload);
        }
        catch (Exception ex)
            when (ex is FormatException or JsonException)
        {
            throw new ValidationException(
                "Invalid inbox cursor.");
        }

        if (cursor is null ||
            cursor.Version != 1 ||
            cursor.ActorId != actorId ||
            cursor.IsArchived != archived ||
            cursor.ConnectionId == Guid.Empty ||
            cursor.ActivityAt.Kind != DateTimeKind.Utc)
        {
            throw new ValidationException(
                "Invalid inbox cursor.");
        }

        return cursor;
    }

    public async Task<ChatInboxPageDto> GetChatInboxAsync(
        Guid actorId,
        ChatInboxRequestDto request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        ConnectMeValidator.ValidateId(
            actorId, nameof(actorId));

        ConnectMeValidator.ValidatePagination(request.Limit);

        var existing = _db.Database.CurrentTransaction;

        if (existing is not null)
        {
            if (existing.GetDbTransaction().IsolationLevel
                != IsolationLevel.Serializable)
            {
                throw new InvalidOperationException(
                    "Serializable read isolation is required.");
            }

            return await ReadAsync(
                actorId, request, cancellationToken);
        }

        await using var transaction =
            await _db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        var result = await ReadAsync(
            actorId, request, cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return result;
    }

    private async Task<ChatInboxPageDto> ReadAsync(
        Guid actorId,
        ChatInboxRequestDto request,
        CancellationToken cancellationToken)
    {
        if (!await _core.IsActiveTravelerAsync(
                actorId, cancellationToken))
        {
            throw new UnauthorizedAccessException(
                "An active traveler account is required.");
        }

        InboxCursor? cursor = request.Cursor is null
            ? null
            : Decode(
                request.Cursor,
                actorId,
                request.IsArchived);

        var connections = await _db.Connections
            .AsNoTracking()
            .Where(connection =>
                connection.UserLowId == actorId ||
                connection.UserHighId == actorId)
            .Select(connection => new
            {
                connection.ConnectionId,
                connection.CreatedAt,

                TravelerId =
                    connection.UserLowId == actorId
                        ? connection.UserHighId
                        : connection.UserLowId
            })
            .ToListAsync(cancellationToken);

        var connectionIds = connections
            .Select(item => item.ConnectionId)
            .ToArray();

        var travelerIds = connections
            .Select(item => item.TravelerId)
            .Distinct()
            .ToArray();

        var preferences = await _db.ConversationPreferences
            .AsNoTracking()
            .Where(item =>
                item.UserId == actorId &&
                connectionIds.Contains(item.ConnectionId))
            .ToDictionaryAsync(
                item => item.ConnectionId,
                cancellationToken);

        var names = await _db.Profiles
            .AsNoTracking()
            .Where(profile =>
                travelerIds.Contains(profile.UserId))
            .Select(profile => new
            {
                profile.UserId,
                profile.DisplayName
            })
            .ToDictionaryAsync(
                profile => profile.UserId,
                profile => profile.DisplayName,
                cancellationToken);

        var blockedUsers = await _db.Blocks
            .AsNoTracking()
            .Where(block =>
                (block.BlockerId == actorId &&
                 travelerIds.Contains(block.BlockedId))
                ||
                (block.BlockedId == actorId &&
                 travelerIds.Contains(block.BlockerId)))
            .Select(block =>
                block.BlockerId == actorId
                    ? block.BlockedId
                    : block.BlockerId)
            .ToListAsync(cancellationToken);

        var blockedIds = blockedUsers.ToHashSet();

        var rows = new List<InboxRow>();

        foreach (var connection in connections)
        {
            cancellationToken.ThrowIfCancellationRequested();

            preferences.TryGetValue(
                connection.ConnectionId,
                out var preference);

            if (preference?.HiddenFromInbox == true)
                continue;

            bool archived = preference?.IsArchived ?? false;

            if (request.IsArchived.HasValue &&
                request.IsArchived.Value != archived)
            {
                continue;
            }

            Guid connectionId = connection.ConnectionId;
            Guid otherId = connection.TravelerId;

            bool blocked = blockedIds.Contains(otherId);

            string? preview = null;
            DateTimeOffset? lastMessageAt = null;
            int unreadCount = 0;

            // Historical reading remains available subject to
            // current actor eligibility and content visibility.
            // This does not authorize new communication.
            {
                var historical =
                    new ConnectMeHistoricalVisibilityRepository(_db);

                var visibleMessages = historical
                    .HistoricalTimeline(actorId)
                    .Where(message =>
                        message.ConnectionId == connectionId);

                var lastMessage = await visibleMessages
                    .OrderByDescending(message =>
                        message.Sequence)
                    .Select(message => new
                    {
                        message.SentAt,
                        message.Kind,
                        message.DeletedForEveryoneAt,

                        Text =
                            message.DeletedForEveryoneAt == null &&
                            message.Kind == "Text"
                                ? message.Text
                                : null
                    })
                    .FirstOrDefaultAsync(cancellationToken);

                if (lastMessage is not null)
                {
                    lastMessageAt = lastMessage.SentAt;

                    preview =
                        lastMessage.DeletedForEveryoneAt != null
                            ? "Message deleted"
                            : lastMessage.Kind switch
                            {
                                "Text" => lastMessage.Text,
                                "Image" => "Image",
                                "Pdf" => "PDF",
                                "Location" => "Location",
                                "Contact" => "Contact",
                                "TripShare" => "Trip plan",
                                _ => null
                            };
                }

                unreadCount = await visibleMessages
                    .CountAsync(message =>
                        message.SenderId == otherId &&
                        message.DeletedForEveryoneAt == null &&

                        !_db.MessageReceipts.Any(receipt =>
                            receipt.MessageId ==
                                message.MessageId &&
                            receipt.RecipientId == actorId &&
                            receipt.ReadAt != null),
                        cancellationToken);
            }

            names.TryGetValue(otherId, out var name);

            rows.Add(new InboxRow
            {
                ConnectionId = connectionId,
                CreatedAt = connection.CreatedAt,
                TravelerId = otherId,
                Name = name,
                IsPinned = preference?.IsPinned ?? false,
                IsMuted = preference?.IsMuted ?? false,
                IsArchived = archived,
                MarkedUnread =
                    preference?.MarkedUnread ?? false,
                IsBlocked = blocked,
                Version = preference?.RowVersion,
                LastMessageAt = lastMessageAt,
                Preview = preview,
                UnreadCount = unreadCount
            });
        }

        // Deterministic keyset ordering with bounded output.
        // SQL-side pagination optimization remains pending
        // performance verification for large inboxes.

        var ordered = rows
            .Select(row => new
            {
                Row = row,
                ActivityAt =
                    (row.LastMessageAt ?? row.CreatedAt)
                    .UtcDateTime
            })
            .OrderByDescending(item => item.Row.IsPinned)
            .ThenByDescending(item => item.ActivityAt)
            .ThenByDescending(item => item.Row.ConnectionId);

        var filtered = ordered.Where(item =>
            cursor is null ||
            (
                cursor.IsPinned &&
                !item.Row.IsPinned
            )
            ||
            (
                cursor.IsPinned == item.Row.IsPinned &&
                (
                    item.ActivityAt < cursor.ActivityAt ||
                    (
                        item.ActivityAt == cursor.ActivityAt &&
                        item.Row.ConnectionId.CompareTo(
                            cursor.ConnectionId) < 0
                    )
                )
            ));

        var page = filtered
            .Take(request.Limit + 1)
            .ToList();

        bool hasMore = page.Count > request.Limit;

        if (hasMore)
            page.RemoveAt(page.Count - 1);

        var conversations = page.Select(item =>
            new ChatInboxDto
            {
                ConnectionId = item.Row.ConnectionId,
                TravelerId = item.Row.TravelerId,

                FullName = item.Row.Name ?? string.Empty,
                ProfileImageUrl = null,

                LastMessage = item.Row.Preview,
                LastMessageAt =
                    item.Row.LastMessageAt?.UtcDateTime,

                UnreadCount = item.Row.UnreadCount,

                IsPinned = item.Row.IsPinned,
                IsMuted = item.Row.IsMuted,
                IsArchived = item.Row.IsArchived,
                MarkedUnread = item.Row.MarkedUnread,
                IsBlocked = item.Row.IsBlocked,

                Version = item.Row.Version?.ToArray() ?? Array.Empty<byte>()
            })
            .ToArray();

        string? nextCursor = null;

        if (hasMore)
        {
            var last = page[^1];

            nextCursor = Encode(new InboxCursor(
                1,
                actorId,
                request.IsArchived,
                last.Row.IsPinned,
                last.ActivityAt,
                last.Row.ConnectionId));
        }

        return new ChatInboxPageDto
        {
            Conversations = conversations,
            HasMore = hasMore,
            NextCursor = nextCursor
        };
    }

    private sealed class InboxRow
    {
        public Guid ConnectionId { get; init; }
        public DateTimeOffset CreatedAt { get; init; }
        public Guid TravelerId { get; init; }
        public string? Name { get; init; }

        public bool IsPinned { get; init; }
        public bool IsMuted { get; init; }
        public bool IsArchived { get; init; }
        public bool MarkedUnread { get; init; }
        public bool IsBlocked { get; init; }

        public byte[]? Version { get; init; }
        public DateTimeOffset? LastMessageAt { get; init; }
        public string? Preview { get; init; }
        public int UnreadCount { get; init; }
    }
}
