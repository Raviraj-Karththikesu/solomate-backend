using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Services.ConnectMe.Validation;

namespace Solo_Mate_backend.Repositories.ConnectMe;

/// <summary>
/// Internal discovery query composition.
///
/// Projects approved public profile information only.
/// Applies current traveler eligibility, discovery visibility
/// and bilateral block restrictions at database query level.
///
/// No endpoints, independent writes, media access or
/// unapproved trip visibility assumptions.
/// </summary>
public sealed class ConnectMeDiscoveryProjectionRepository
{
    private readonly AppDbContext _db;

    public ConnectMeDiscoveryProjectionRepository(
        AppDbContext db)
    {
        _db = db ??
            throw new ArgumentNullException(nameof(db));
    }

    public sealed record PublicTravelerProjection(
        Guid UserId,
        string DisplayName,
        string CountryCode,
        bool EmailVerified)
    {
        public PublicTravelerProjection()
            : this(Guid.Empty, string.Empty, string.Empty, false)
        {
        }
    }

    public sealed record PublicProfileProjection(
        Guid UserId,
        string DisplayName,
        string CountryCode,
        string? Bio,
        bool EmailVerified);

    public sealed record InterestProjection(
        Guid UserId,
        Guid InterestId,
        string Name)
    {
        public InterestProjection()
            : this(Guid.Empty, Guid.Empty, string.Empty)
        {
        }
    }

    internal async Task EnsureActiveInterestIdsAsync(
        IReadOnlyCollection<Guid> interestIds,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(interestIds);

        if (interestIds.Count == 0)
            return;

        var ids = interestIds.Distinct().ToArray();

        if (ids.Any(id => id == Guid.Empty))
            throw new System.ComponentModel.DataAnnotations
                .ValidationException("Invalid interest identifier.");

        int matched = await _db.Interests
            .AsNoTracking()
            .CountAsync(interest =>
                interest.IsActive &&
                ids.Contains(interest.InterestId),
                cancellationToken);

        if (matched != ids.Length)
            throw new System.ComponentModel.DataAnnotations
                .ValidationException(
                    "One or more interests are unavailable.");
    }

    private IQueryable<Guid> EligibleTravelerIds()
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

    public async Task EnsureEligibleActorAsync(
        Guid actorId,
        CancellationToken cancellationToken = default)
    {
        ConnectMeValidator.ValidateId(
            actorId, nameof(actorId));

        if (!await EligibleTravelerIds()
            .AnyAsync(id => id == actorId, cancellationToken))
        {
            throw new UnauthorizedAccessException(
                "An eligible traveler account is required.");
        }
    }

    private IQueryable<Guid> VisibleTravelerIds(
        Guid actorId,
        bool allowExistingRelationship)
    {
        return EligibleTravelerIds().Where(targetId =>
            targetId != actorId &&

            _db.Users.Any(user =>
                user.UserId == actorId &&
                user.IsActive &&
                user.Role == UserRole.Traveler &&
                !_db.AccountRestrictions.Any(restriction =>
                    restriction.UserId == actorId &&
                    restriction.EndedAt == null)) &&

            !_db.Blocks.Any(block =>
                (block.BlockerId == actorId &&
                 block.BlockedId == targetId) ||
                (block.BlockerId == targetId &&
                 block.BlockedId == actorId)) &&

            (
                _db.DiscoveryPreferences.Any(preference =>
                    preference.UserId == targetId &&
                    preference.DiscoveryEnabled)

                ||

                (allowExistingRelationship &&

                    (
                        _db.Connections.Any(connection =>
                            connection.Status == "Active" &&
                            (
                                (connection.UserLowId == actorId &&
                                 connection.UserHighId == targetId) ||
                                (connection.UserLowId == targetId &&
                                 connection.UserHighId == actorId)
                            ))

                        ||

                        _db.ConnectionRequests.Any(request =>
                            request.Status == "Pending" &&
                            (
                                (request.SenderId == actorId &&
                                 request.RecipientId == targetId) ||
                                (request.SenderId == targetId &&
                                 request.RecipientId == actorId)
                            ))
                    ))
            ));
    }

    /// <summary>
    /// Composable discovery query for subsequent server-side
    /// filtering and protected cursor pagination.
    /// Existing relationships do not bypass discovery privacy
    /// in the general discovery list.
    /// </summary>
    internal IQueryable<PublicTravelerProjection>
        QueryDiscoverableTravelers(Guid actorId)
    {
        ConnectMeValidator.ValidateId(
            actorId, nameof(actorId));

        var visible = VisibleTravelerIds(
            actorId, allowExistingRelationship: false);

        return
            from profile in _db.Profiles.AsNoTracking()
            join user in _db.Users.AsNoTracking()
                on profile.UserId equals user.UserId
            where visible.Contains(user.UserId)
            select new PublicTravelerProjection
            {
                UserId = user.UserId,
                DisplayName = profile.DisplayName,
                CountryCode = profile.CountryCode,
                EmailVerified = user.IsEmailVerified
            };
    }

    /// <summary>
    /// Returns permitted public profile details.
    /// Accepted relationships and authorized pending requests
    /// may permit profile access when discovery is disabled.
    /// Blocking and account eligibility remain mandatory.
    /// </summary>
    public async Task<PublicProfileProjection?>
        GetAuthorizedProfileAsync(
            Guid actorId,
            Guid travelerId,
            CancellationToken cancellationToken = default)
    {
        TravelerDiscoveryValidator.ValidateTravelerProfile(
            actorId, travelerId);

        await EnsureEligibleActorAsync(
            actorId, cancellationToken);

        var visible = VisibleTravelerIds(
            actorId, allowExistingRelationship: true);

        var query =
            from profile in _db.Profiles.AsNoTracking()
            join user in _db.Users.AsNoTracking()
                on profile.UserId equals user.UserId
            where user.UserId == travelerId &&
                  visible.Contains(user.UserId)
            select new PublicProfileProjection(
                user.UserId,
                profile.DisplayName,
                profile.CountryCode,
                profile.Bio,
                user.IsEmailVerified);

        return await query.SingleOrDefaultAsync(
            cancellationToken);
    }

    /// <summary>
    /// Canonical active interests for the authenticated actor.
    /// </summary>
    public async Task<IReadOnlyList<InterestProjection>>
        GetActorInterestsAsync(
            Guid actorId,
            CancellationToken cancellationToken = default)
    {
        await EnsureEligibleActorAsync(
            actorId, cancellationToken);

        var query =
            from link in _db.UserInterests.AsNoTracking()
            join interest in _db.Interests.AsNoTracking()
                on link.InterestId equals interest.InterestId
            where link.UserId == actorId &&
                  interest.IsActive &&
                  _db.Users.Any(user =>
                      user.UserId == actorId &&
                      user.IsActive &&
                      user.Role == UserRole.Traveler &&
                      !_db.AccountRestrictions.Any(restriction =>
                          restriction.UserId == actorId &&
                          restriction.EndedAt == null))
            select new InterestProjection
            {
                UserId = link.UserId,
                InterestId = interest.InterestId,
                Name = interest.Name
            };

        return await query
            .Distinct()
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Interests are exposed only for profiles permitted
    /// by the corresponding discovery or detail access rules.
    /// </summary>
    internal IQueryable<InterestProjection>
        QueryVisibleInterests(
            Guid actorId,
            bool allowExistingRelationship)
    {
        ConnectMeValidator.ValidateId(
            actorId, nameof(actorId));

        var visible = VisibleTravelerIds(
            actorId, allowExistingRelationship);

        return
            from link in _db.UserInterests.AsNoTracking()
            join interest in _db.Interests.AsNoTracking()
                on link.InterestId equals interest.InterestId
            where interest.IsActive &&
                  visible.Contains(link.UserId)
            select new InterestProjection
            {
                UserId = link.UserId,
                InterestId = interest.InterestId,
                Name = interest.Name
            };
    }

    /// <summary>
    /// Validates the actor's own trip context only.
    /// Does not authorize other travelers' trip exposure.
    /// </summary>
    public async Task EnsureOwnedTripAsync(
        Guid actorId,
        Guid tripId,
        CancellationToken cancellationToken = default)
    {
        ConnectMeValidator.ValidateId(
            tripId, nameof(tripId));

        await EnsureEligibleActorAsync(
            actorId, cancellationToken);

        // Business date follows Sri Lanka local time.
        var today = DateOnly.FromDateTime(
            DateTimeOffset.UtcNow
                .ToOffset(TimeSpan.FromMinutes(330))
                .DateTime);

        bool owned = await _db.Trips
            .AsNoTracking()
            .AnyAsync(trip =>
                trip.TripId == tripId &&
                trip.UserId == actorId &&
                !trip.IsDeleted &&
                (
                    (trip.Status == "Saved" &&
                     trip.StartDate >= today) ||
                    (trip.Status == "InProgress" &&
                     trip.StartDate <= today &&
                     trip.EndDate >= today)
                ) &&
                _db.Users.Any(user =>
                      user.UserId == actorId &&
                      user.IsActive &&
                      user.Role == UserRole.Traveler &&
                      !_db.AccountRestrictions.Any(restriction =>
                          restriction.UserId == actorId &&
                          restriction.EndedAt == null)),
                cancellationToken);

        if (!owned)
        {
            throw new UnauthorizedAccessException(
                "Trip access denied.");
        }
    }
}
