using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Interfaces.Repositories.ConnectMe;
using Solo_Mate_backend.Services.ConnectMe.Validation;

namespace Solo_Mate_backend.Repositories.ConnectMe;

/// <summary>
/// Database-backed message authorization and integrity queries.
///
/// Actor-independent existence checks are internal supporting
/// queries and must not be exposed directly to API clients.
///
/// Mutations must recheck authorization inside their own
/// transaction boundaries.
/// </summary>
public sealed class ConnectMeMessageRepository :
    IMessageRepository
{
    private readonly AppDbContext _db;
    private readonly ConnectMeCoreRepository _core;

    public ConnectMeMessageRepository(AppDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _core = new ConnectMeCoreRepository(db);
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

    public Task<bool> IsConnectionActiveAsync(
        Guid connectionId,
        CancellationToken cancellationToken = default)
    {
        ConnectMeValidator.ValidateId(
            connectionId, nameof(connectionId));

        return _db.Connections
            .AsNoTracking()
            .AnyAsync(connection =>
                connection.ConnectionId == connectionId &&
                connection.Status == "Active",
                cancellationToken);
    }

    public Task<bool> MessageExistsAsync(
        Guid messageId,
        CancellationToken cancellationToken = default)
    {
        ConnectMeValidator.ValidateId(
            messageId, nameof(messageId));

        return _db.Messages
            .AsNoTracking()
            .AnyAsync(message =>
                message.MessageId == messageId,
                cancellationToken);
    }

    public Task<bool> IsMessageOwnerAsync(
        Guid messageId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        ConnectMeValidator.ValidateId(
            messageId, nameof(messageId));

        ConnectMeValidator.ValidateId(
            userId, nameof(userId));

        return _db.Messages
            .AsNoTracking()
            .AnyAsync(message =>
                message.MessageId == messageId &&
                message.SenderId == userId &&
                _db.Users.Any(user =>
                    user.UserId == userId &&
                    user.IsActive &&
                    user.Role == UserRole.Traveler &&
                    !_db.AccountRestrictions.Any(restriction =>
                        restriction.UserId == user.UserId &&
                        restriction.EndedAt == null)) &&
                _db.Connections.Any(connection =>
                    connection.ConnectionId ==
                        message.ConnectionId &&
                    (connection.UserLowId == userId ||
                     connection.UserHighId == userId)),
                cancellationToken);
    }

    /// <summary>
    /// Returns messages eligible for content-based operations.
    ///
    /// Globally deleted messages, personal hidden messages
    /// and messages at or below the actor's clear cutoff
    /// are excluded.
    ///
    /// Communication-oriented content access remains denied
    /// while either directional block exists.
    ///
    /// Disconnection alone does not erase message visibility.
    /// </summary>
    internal IQueryable<Message> VisibleMessages(Guid userId)
    {
        ConnectMeValidator.ValidateId(
            userId, nameof(userId));

        return _db.Messages
            .AsNoTracking()
            .Where(message =>
                message.DeletedForEveryoneAt == null &&

                _db.Users.Any(user =>
                    user.UserId == userId &&
                    user.IsActive &&
                    user.Role == UserRole.Traveler &&
                    !_db.AccountRestrictions.Any(restriction =>
                        restriction.UserId == user.UserId &&
                        restriction.EndedAt == null)) &&

                _db.Connections.Any(connection =>
                    connection.ConnectionId ==
                        message.ConnectionId &&

                    (connection.UserLowId == userId ||
                     connection.UserHighId == userId) &&

                    (message.SenderId == connection.UserLowId ||
                     message.SenderId == connection.UserHighId) &&

                    !_db.Blocks.Any(block =>
                        (block.BlockerId ==
                            connection.UserLowId &&
                         block.BlockedId ==
                            connection.UserHighId)
                        ||
                        (block.BlockerId ==
                            connection.UserHighId &&
                         block.BlockedId ==
                            connection.UserLowId))) &&

                !_db.MessageVisibilities.Any(visibility =>
                    visibility.MessageId ==
                        message.MessageId &&
                    visibility.UserId == userId) &&

                !_db.ConversationPreferences.Any(preference =>
                    preference.ConnectionId ==
                        message.ConnectionId &&
                    preference.UserId == userId &&
                    message.Sequence <=
                        preference.LastClearedSequence));
    }

    public Task<bool> IsMessageVisibleToUserAsync(
        Guid messageId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        ConnectMeValidator.ValidateId(
            messageId, nameof(messageId));

        return VisibleMessages(userId)
            .AnyAsync(message =>
                message.MessageId == messageId,
                cancellationToken);
    }

    public Task<bool> IsMessageInConnectionAsync(
        Guid messageId,
        Guid connectionId,
        CancellationToken cancellationToken = default)
    {
        ConnectMeValidator.ValidateId(
            messageId, nameof(messageId));

        ConnectMeValidator.ValidateId(
            connectionId, nameof(connectionId));

        return _db.Messages
            .AsNoTracking()
            .AnyAsync(message =>
                message.MessageId == messageId &&
                message.ConnectionId == connectionId,
                cancellationToken);
    }

    public Task<bool> ClientMessageExistsAsync(
        Guid senderId,
        Guid clientMessageId,
        CancellationToken cancellationToken = default)
    {
        ConnectMeValidator.ValidateId(
            senderId, nameof(senderId));

        ConnectMeValidator.ValidateId(
            clientMessageId, nameof(clientMessageId));

        return _db.Messages
            .AsNoTracking()
            .AnyAsync(message =>
                message.SenderId == senderId &&
                message.ClientMessageId == clientMessageId &&
                _db.Users.Any(user =>
                    user.UserId == senderId &&
                    user.IsActive &&
                    user.Role == UserRole.Traveler &&
                    !_db.AccountRestrictions.Any(restriction =>
                        restriction.UserId == user.UserId &&
                        restriction.EndedAt == null)),
                cancellationToken);
    }

    public Task<bool> HasBlockInConnectionAsync(
        Guid connectionId,
        CancellationToken cancellationToken = default)
    {
        ConnectMeValidator.ValidateId(
            connectionId, nameof(connectionId));

        return _db.Connections
            .AsNoTracking()
            .AnyAsync(connection =>
                connection.ConnectionId == connectionId &&

                _db.Blocks.Any(block =>
                    (block.BlockerId == connection.UserLowId &&
                     block.BlockedId == connection.UserHighId)
                    ||
                    (block.BlockerId == connection.UserHighId &&
                     block.BlockedId == connection.UserLowId)),
                cancellationToken);
    }
}
