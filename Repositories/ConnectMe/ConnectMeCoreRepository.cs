using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Interfaces.Repositories.ConnectMe;
using Solo_Mate_backend.Services.ConnectMe.Policies;
using Solo_Mate_backend.Services.ConnectMe.Validation;

namespace Solo_Mate_backend.Repositories.ConnectMe;

/// <summary>
/// Core database-backed eligibility, relationship and
/// conversation preference queries.
///
/// These queries are supporting authorization checks.
/// Mutation implementations must recheck authorization
/// inside their own transaction boundaries.
/// </summary>
public sealed class ConnectMeCoreRepository :
    IConnectionRequestRepository,
    ITravelerDiscoveryRepository,
    IChatPreferencesRepository
{
    private readonly AppDbContext _db;

    public ConnectMeCoreRepository(AppDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    private IQueryable<User> ActiveTravelers()
    {
        return _db.Users.AsNoTracking()
            .Where(user =>
                user.IsActive &&
                user.Role == UserRole.Traveler &&

                !_db.AccountRestrictions.Any(restriction =>
                    restriction.UserId == user.UserId &&
                    restriction.EndedAt == null));
    }

    public Task<bool> IsActiveTravelerAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        ConnectMeValidator.ValidateId(userId, nameof(userId));

        return ActiveTravelers()
            .AnyAsync(
                user => user.UserId == userId,
                cancellationToken);
    }

    public Task<bool> HasPendingRequestAsync(
        Guid firstUserId,
        Guid secondUserId,
        CancellationToken cancellationToken = default)
    {
        ConnectMeValidator.ValidateDifferentUsers(
            firstUserId, secondUserId);

        return _db.ConnectionRequests
            .AsNoTracking()
            .AnyAsync(request =>
                request.Status == "Pending" &&
                (
                    (request.SenderId == firstUserId &&
                     request.RecipientId == secondUserId)
                    ||
                    (request.SenderId == secondUserId &&
                     request.RecipientId == firstUserId)
                ),
                cancellationToken);
    }

    public Task<bool> HasActiveConnectionAsync(
        Guid firstUserId,
        Guid secondUserId,
        CancellationToken cancellationToken = default)
    {
        var pair = CanonicalTravelerPair.Order(
            firstUserId, secondUserId);

        return _db.Connections
            .AsNoTracking()
            .AnyAsync(connection =>
                connection.UserLowId == pair.UserLowId &&
                connection.UserHighId == pair.UserHighId &&
                connection.Status == "Active",
                cancellationToken);
    }

    public Task<bool> HasBlockBetweenUsersAsync(
        Guid firstUserId,
        Guid secondUserId,
        CancellationToken cancellationToken = default)
    {
        ConnectMeValidator.ValidateDifferentUsers(
            firstUserId, secondUserId);

        return _db.Blocks
            .AsNoTracking()
            .AnyAsync(block =>
                (block.BlockerId == firstUserId &&
                 block.BlockedId == secondUserId)
                ||
                (block.BlockerId == secondUserId &&
                 block.BlockedId == firstUserId),
                cancellationToken);
    }

    public Task<bool> IsDiscoveryEnabledAsync(
        Guid travelerId,
        CancellationToken cancellationToken = default)
    {
        ConnectMeValidator.ValidateId(
            travelerId, nameof(travelerId));

        return _db.DiscoveryPreferences
            .AsNoTracking()
            .AnyAsync(preference =>
                preference.UserId == travelerId &&
                preference.DiscoveryEnabled &&
                ActiveTravelers().Any(user =>
                    user.UserId == preference.UserId),
                cancellationToken);
    }

    public Task<bool> IsTripOwnedByTravelerAsync(
        Guid tripId,
        Guid travelerId,
        CancellationToken cancellationToken = default)
    {
        ConnectMeValidator.ValidateId(
            tripId, nameof(tripId));

        ConnectMeValidator.ValidateId(
            travelerId, nameof(travelerId));

        return _db.Trips.AsNoTracking()
            .AnyAsync(trip =>
                trip.TripId == tripId &&
                trip.UserId == travelerId &&
                !trip.IsDeleted &&
                ActiveTravelers().Any(user =>
                    user.UserId == trip.UserId),
                cancellationToken);
    }

    public Task<bool> IsEmailVerifiedAsync(
        Guid travelerId,
        CancellationToken cancellationToken = default)
    {
        ConnectMeValidator.ValidateId(
            travelerId, nameof(travelerId));

        return ActiveTravelers()
            .AnyAsync(user =>
                user.UserId == travelerId &&
                user.IsEmailVerified,
                cancellationToken);
    }

    public Task<bool> IsConnectionParticipantAsync(
        Guid connectionId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        ConnectMeValidator.ValidateId(
            connectionId, nameof(connectionId));

        ConnectMeValidator.ValidateId(
            userId, nameof(userId));

        return _db.Connections.AsNoTracking()
            .AnyAsync(connection =>
                connection.ConnectionId == connectionId &&
                (connection.UserLowId == userId ||
                 connection.UserHighId == userId) &&
                ActiveTravelers().Any(user =>
                    user.UserId == userId),
                cancellationToken);
    }

    private IQueryable<ConversationPreference>
        AuthorizedPreferences(
            Guid connectionId,
            Guid userId)
    {
        ConnectMeValidator.ValidateId(
            connectionId, nameof(connectionId));

        ConnectMeValidator.ValidateId(
            userId, nameof(userId));

        return _db.ConversationPreferences
            .AsNoTracking()
            .Where(preference =>
                preference.ConnectionId == connectionId &&
                preference.UserId == userId &&
                ActiveTravelers().Any(user =>
                    user.UserId == userId) &&
                _db.Connections.Any(connection =>
                    connection.ConnectionId == connectionId &&
                    (connection.UserLowId == userId ||
                     connection.UserHighId == userId)));
    }

    public Task<bool> PreferencesExistAsync(
        Guid connectionId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return AuthorizedPreferences(connectionId, userId)
            .AnyAsync(cancellationToken);
    }

    public Task<byte[]?> GetPreferenceVersionAsync(
        Guid connectionId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return AuthorizedPreferences(connectionId, userId)
            .Select(preference => (byte[]?)preference.RowVersion)
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<long> GetLastClearedSequenceAsync(
        Guid connectionId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        long? sequence = await
            AuthorizedPreferences(connectionId, userId)
                .Select(preference =>
                    (long?)preference.LastClearedSequence)
                .SingleOrDefaultAsync(cancellationToken);

        if (sequence.HasValue)
            return sequence.Value;

        if (!await IsConnectionParticipantAsync(
                connectionId, userId, cancellationToken))
        {
            throw new UnauthorizedAccessException(
                "Conversation access denied.");
        }

        return 0L;
    }
}
