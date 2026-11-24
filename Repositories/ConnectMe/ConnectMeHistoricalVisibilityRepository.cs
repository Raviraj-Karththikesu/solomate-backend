using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Services.ConnectMe.Validation;

namespace Solo_Mate_backend.Repositories.ConnectMe;

/// <summary>
/// Historical-read authorization foundation for
/// approved Checkpoint D policies.
///
/// Blocking and disconnection alone do not revoke
/// previously authorized historical content.
///
/// These queries must not replace communication
/// authorization for new messages, edits, replies,
/// forwarding, uploads, receipts or live events.
///
/// Raw persistence entities and storage keys must not
/// be returned to API clients.
///
/// Composition and SQL runtime verification remain
/// separate integration stages.
/// </summary>
public sealed class ConnectMeHistoricalVisibilityRepository
{
    private readonly AppDbContext _db;

    public ConnectMeHistoricalVisibilityRepository(
        AppDbContext db)
    {
        _db = db ??
            throw new ArgumentNullException(nameof(db));
    }

    private IQueryable<Guid> EligibleActorIds()
    {
        return _db.Users
            .AsNoTracking()
            .Where(user =>
                user.IsActive &&
                user.Role == UserRole.Traveler &&

                !_db.AccountRestrictions.Any(restriction =>
                    restriction.UserId == user.UserId &&
                    restriction.EndedAt == null))
            .Select(user => user.UserId);
    }

    internal IQueryable<Connection>
        AuthorizedHistoricalConnections(Guid actorId)
    {
        ConnectMeValidator.ValidateId(
            actorId, nameof(actorId));

        // Actor eligibility remains inside the SQL query.

        return _db.Connections
            .AsNoTracking()
            .Where(connection =>

                _db.Users.Any(user =>
                    user.UserId == actorId &&
                    user.IsActive &&
                    user.Role == UserRole.Traveler &&

                    !_db.AccountRestrictions.Any(restriction =>
                        restriction.UserId == user.UserId &&
                        restriction.EndedAt == null)) &&

                (
                    connection.UserLowId == actorId ||
                    connection.UserHighId == actorId
                ) &&

                connection.UserLowId !=
                    connection.UserHighId &&

                (
                    connection.Status == "Active" ||
                    connection.Status == "Disconnected"
                ));

        // Intentionally no bilateral block exclusion.
        //
        // Historical membership does not imply
        // permission to communicate.
    }

    public Task<bool> CanReadHistoryAsync(
        Guid actorId,
        Guid connectionId,
        CancellationToken cancellationToken = default)
    {
        ConnectMeValidator.ValidateId(
            connectionId, nameof(connectionId));

        return AuthorizedHistoricalConnections(actorId)
            .AnyAsync(
                connection =>
                    connection.ConnectionId == connectionId,
                cancellationToken);
    }

    /// <summary>
    /// Authorized historical message rows.
    ///
    /// Includes global tombstones for explicitly redacted
    /// history and synchronization projections only.
    ///
    /// Callers must not expose raw deleted content.
    /// </summary>
    internal IQueryable<Message>
        HistoricalTimeline(Guid actorId)
    {
        var connections =
            AuthorizedHistoricalConnections(actorId);

        return _db.Messages
            .AsNoTracking()
            .Where(message =>

                message.Sequence > 0 &&

                connections.Any(connection =>

                    connection.ConnectionId ==
                        message.ConnectionId &&

                    message.Sequence <=
                        connection.LastMessageSequence &&

                    (
                        message.SenderId ==
                            connection.UserLowId ||
                        message.SenderId ==
                            connection.UserHighId
                    )) &&

                !_db.MessageVisibilities.Any(visibility =>

                    visibility.MessageId ==
                        message.MessageId &&

                    visibility.UserId == actorId) &&

                !_db.ConversationPreferences.Any(preference =>

                    preference.ConnectionId ==
                        message.ConnectionId &&

                    preference.UserId == actorId &&

                    message.Sequence <=
                        preference.LastClearedSequence));
    }

    /// <summary>
    /// Historical content projection foundation.
    ///
    /// Excludes globally deleted messages in addition
    /// to actor-specific hidden and cleared content.
    ///
    /// Does not authorize new communication.
    /// </summary>
    internal IQueryable<Message>
        VisibleHistoricalContent(Guid actorId)
    {
        return HistoricalTimeline(actorId)
            .Where(message =>
                message.DeletedForEveryoneAt == null);
    }

    public Task<bool> CanReadHistoricalMessageAsync(
        Guid actorId,
        Guid messageId,
        CancellationToken cancellationToken = default)
    {
        ConnectMeValidator.ValidateId(
            messageId, nameof(messageId));

        return VisibleHistoricalContent(actorId)
            .AnyAsync(
                message =>
                    message.MessageId == messageId,
                cancellationToken);
    }

    /// <summary>
    /// Historical attachment metadata authorization.
    ///
    /// Requires an approved ready attachment associated
    /// with a currently visible historical message.
    ///
    /// This does not implement file downloads or
    /// authorize disclosure of storage keys.
    /// </summary>
    internal IQueryable<Attachment>
        VisibleHistoricalAttachments(Guid actorId)
    {
        var visible =
            VisibleHistoricalContent(actorId);

        return _db.Attachments
            .AsNoTracking()
            .Where(attachment =>

                attachment.Status == "Ready" &&

                attachment.RevokedAt == null &&

                attachment.MessageId.HasValue &&

                visible.Any(message =>

                    message.MessageId ==
                        attachment.MessageId &&

                    message.ConnectionId ==
                        attachment.ConnectionId));
    }

    public Task<bool> CanReadHistoricalAttachmentAsync(
        Guid actorId,
        Guid attachmentId,
        CancellationToken cancellationToken = default)
    {
        ConnectMeValidator.ValidateId(
            attachmentId, nameof(attachmentId));

        return VisibleHistoricalAttachments(actorId)
            .AnyAsync(
                attachment =>
                    attachment.AttachmentId == attachmentId,
                cancellationToken);
    }
}
