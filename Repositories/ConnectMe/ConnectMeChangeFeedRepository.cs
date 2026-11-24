using Solo_Mate_backend.Services.ConnectMe.Security;
using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.DTOs.ConnectMe;
using Solo_Mate_backend.Interfaces.Repositories.ConnectMe;
using Solo_Mate_backend.Services.ConnectMe.Validation;

namespace Solo_Mate_backend.Repositories.ConnectMe;

/// <summary>
/// Actor-scoped change notification metadata.
///
/// Raw persisted event payloads are never returned.
/// Clients must refresh authorized history or inbox data.
///
/// Final event catalog, message projections, cursor integrity,
/// retention and runtime registration remain deferred.
/// </summary>
public sealed class ConnectMeChangeFeedRepository :
    IChangeFeedRepository
{
    private readonly AppDbContext _db;
    private readonly ConnectMeCursorProtector _cursorProtector;
    private readonly ConnectMeCoreRepository _core;
    private readonly ConnectMeHistoricalVisibilityRepository _historical;

    public ConnectMeChangeFeedRepository(
        AppDbContext db,
        ConnectMeCursorProtector cursorProtector)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _cursorProtector = cursorProtector ??
            throw new ArgumentNullException(nameof(cursorProtector));

        _core = new ConnectMeCoreRepository(db);
        _historical = new ConnectMeHistoricalVisibilityRepository(db);
    }

    private sealed record FeedCursor(
        int Version,
        Guid ActorId,
        Guid ConnectionId,
        long Sequence);

    private string Encode(
        Guid actorId,
        Guid connectionId,
        long sequence)
    {
        return _cursorProtector.Protect(
            "change-feed",
            actorId,
            connectionId,
            JsonSerializer.Serialize(
                new FeedCursor(
                    1, actorId, connectionId, sequence)));
    }

    private long Decode(
        string value,
        Guid actorId,
        Guid connectionId)
    {
        if (string.IsNullOrWhiteSpace(value) ||
            value.Length > 4096)
        {
            throw new ValidationException(
                "Invalid change-feed cursor.");
        }

        FeedCursor? cursor;

        try
        {
            string payload = _cursorProtector.Unprotect(
                value, "change-feed",
                actorId, connectionId);

            cursor = JsonSerializer
                .Deserialize<FeedCursor>(payload);
        }
        catch (Exception ex)
            when (ex is FormatException or JsonException)
        {
            throw new ValidationException(
                "Invalid change-feed cursor.");
        }

        if (cursor is null ||
            cursor.Version != 1 ||
            cursor.ActorId != actorId ||
            cursor.ConnectionId != connectionId ||
            cursor.Sequence < 0)
        {
            throw new ValidationException(
                "Invalid change-feed cursor.");
        }

        return cursor.Sequence;
    }

    public Task<bool> IsConnectionParticipantAsync(
        Guid connectionId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return _core.IsConnectionParticipantAsync(
            connectionId,
            userId,
            cancellationToken);
    }

    public async Task<ChangeFeedPageDto> GetChangesAsync(
        Guid connectionId,
        Guid userId,
        ChangeFeedRequestDto request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        ConnectMeValidator.ValidateId(
            connectionId, nameof(connectionId));

        ConnectMeValidator.ValidateId(
            userId, nameof(userId));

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
                connectionId, userId,
                request, cancellationToken);
        }

        await using var transaction =
            await _db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        var result = await ReadAsync(
            connectionId, userId,
            request, cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return result;
    }

    private async Task<ChangeFeedPageDto> ReadAsync(
        Guid connectionId,
        Guid actorId,
        ChangeFeedRequestDto request,
        CancellationToken cancellationToken)
    {
        var connection = await _historical
            .AuthorizedHistoricalConnections(actorId)
            .Where(connection =>
                connection.ConnectionId == connectionId)
            .Select(connection => new
            {
                connection.LastChangeSequence
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (connection is null)
        {
            throw new UnauthorizedAccessException(
                "Conversation synchronization access denied.");
        }

        long upper = connection.LastChangeSequence;

        long after = request.Cursor is null
            ? 0L
            : Decode(
                request.Cursor,
                actorId,
                connectionId);

        if (after > upper)
        {
            return new ChangeFeedPageDto
            {
                ResetRequired = true,
                NextCursor = null,
                Items = Array.Empty<ConversationChangeDto>()
            };
        }

        // Check the physical feed independently of
        // actor-specific audience filtering.

        // Validate the complete physical sequence range.
        // Foreign-audience events count toward continuity.
        // The centralized unique connection/sequence index
        // prevents duplicate sequence numbers.

        long physicalCount = await _db.ChangeFeeds
            .AsNoTracking()
            .Where(change =>
                change.ConnectionId == connectionId &&
                change.ChangeSequence > after &&
                change.ChangeSequence <= upper)
            .LongCountAsync(cancellationToken);

        if (physicalCount != upper - after)
        {
            return new ChangeFeedPageDto
            {
                ResetRequired = true,
                NextCursor = null,
                Items = Array.Empty<ConversationChangeDto>()
            };
        }


        // Read only change metadata, never PayloadJson.
        // Foreign-audience events are excluded in SQL.

        var rows = await _db.ChangeFeeds
            .AsNoTracking()
            .Where(change =>
                change.ConnectionId == connectionId &&
                change.ChangeSequence > after &&
                change.ChangeSequence <= upper &&

                (change.AudienceUserId == null ||
                 change.AudienceUserId == actorId))
            .OrderBy(change => change.ChangeSequence)
            .Take(request.Limit + 1)
            .Select(change => new
            {
                change.ChangeId,
                change.ConnectionId,
                change.ChangeSequence,
                change.EventType,
                change.MessageId,
                change.CreatedAt
            })
            .ToListAsync(cancellationToken);

        bool hasMore = rows.Count > request.Limit;

        if (hasMore)
            rows.RemoveAt(rows.Count - 1);

        Guid[] candidateIds = rows
            .Where(row => row.MessageId.HasValue)
            .Select(row => row.MessageId!.Value)
            .Distinct()
            .ToArray();

        var eligibleIds = await _historical
            .VisibleHistoricalContent(actorId)
            .Where(message =>
                message.ConnectionId == connectionId &&
                candidateIds.Contains(message.MessageId))
            .Select(message => message.MessageId)
            .ToListAsync(cancellationToken);

        var visibleIds = eligibleIds.ToHashSet();

        var items = new List<ConversationChangeDto>();

        foreach (var row in rows)
        {
            // Do not reveal hidden, cleared or deleted
            // message identifiers through stale feed records.
            // A refresh notification remains available.

            Guid? safeMessageId =
                row.MessageId.HasValue &&
                visibleIds.Contains(row.MessageId.Value)
                    ? row.MessageId
                    : null;

            items.Add(new ConversationChangeDto
            {
                ChangeId = row.ChangeId,
                ConnectionId = row.ConnectionId,

                EventType = "RefreshRequired",

                MessageId = safeMessageId,
                Message = null,
                CreatedAt = row.CreatedAt.UtcDateTime
            });
        }

        long nextSequence = hasMore
            ? rows[^1].ChangeSequence
            : upper;

        return new ChangeFeedPageDto
        {
            Items = items,
            ResetRequired = false,

            // Preserve a continuation even when caught up.
            NextCursor = Encode(
                actorId, connectionId, nextSequence)
        };
    }
}
