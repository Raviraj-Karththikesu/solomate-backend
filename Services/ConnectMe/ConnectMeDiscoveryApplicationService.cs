using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.DTOs.ConnectMe;
using Solo_Mate_backend.Repositories.ConnectMe;
using Solo_Mate_backend.Services.ConnectMe.Mapping;
using Solo_Mate_backend.Services.ConnectMe.Policies;
using Solo_Mate_backend.Services.ConnectMe.Validation;

namespace Solo_Mate_backend.Services.ConnectMe;

/// <summary>
/// Internal discovery application composition.
///
/// Not registered for public HTTP access at this checkpoint.
/// Ordinary discovery remains independent of unsupported
/// cross-traveler private trip matching.
/// </summary>
public sealed class ConnectMeDiscoveryApplicationService
{
    private readonly ConnectMeDiscoveryProjectionRepository
        _projection;

    private readonly ConnectMeDiscoveryOrderingPolicy
        _ordering;

    public ConnectMeDiscoveryApplicationService(
        ConnectMeDiscoveryProjectionRepository projection,
        ConnectMeDiscoveryOrderingPolicy ordering)
    {
        _projection = projection ??
            throw new ArgumentNullException(nameof(projection));

        _ordering = ordering ??
            throw new ArgumentNullException(nameof(ordering));
    }

    public sealed record SearchCandidate(
        Guid UserId,
        string DisplayName,
        string CountryCode,
        bool EmailVerified,
        IReadOnlyList<string> Interests,
        TravelerInterestMatchDto Match);

    public sealed record SearchResult(
        IReadOnlyList<SearchCandidate> Travelers,
        string? NextCursor,
        bool HasMore);

    public sealed record ProfileResult(
        Guid UserId,
        string DisplayName,
        string CountryCode,
        string? Bio,
        bool EmailVerified,
        IReadOnlyList<string> Interests,
        TravelerInterestMatchDto Match);

    public sealed class TripMatchUnavailableException
        : NotSupportedException
    {
        public TripMatchUnavailableException()
            : base("Trip Match is currently unavailable.")
        {
        }

        public string Code => "TRIP_MATCH_UNAVAILABLE";
    }

    private static ConnectMeDiscoveryOrderingPolicy.OrderingKey
        GetOrderingKey(SearchCandidate candidate)
    {
        return new ConnectMeDiscoveryOrderingPolicy.OrderingKey(
            candidate.UserId,
            candidate.Match.HasSufficientInterests,
            candidate.Match.MatchPercentage,
            candidate.Match.SharedInterestCount);
    }

    public async Task<SearchResult> SearchAsync(
        Guid actorId,
        TravelerSearchRequestDto request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request.InterestIds is null)
            throw new ValidationException(
                "Interest IDs cannot be null.");

        request = new TravelerSearchRequestDto
        {
            SearchTerm = request.SearchTerm,
            Country = request.Country,
            InterestIds = request.InterestIds
                .Distinct()
                .OrderBy(id => id)
                .ToList(),
            TripId = request.TripId,
            VerifiedOnly = request.VerifiedOnly,
            MinimumMatchPercentage =
                request.MinimumMatchPercentage,
            Cursor = request.Cursor,
            Limit = request.Limit
        };

        TravelerDiscoveryValidator.ValidateSearch(
            actorId, request);

        await _projection.EnsureEligibleActorAsync(
            actorId, cancellationToken);

        // TripId is the existing trip-filter request field.
        // No cross-traveler trip lookup is authorized.
        // Standalone eligible owned-trip context validation
        // remains a separate integration requirement.
        if (request.TripId.HasValue)
        {
            await _projection.EnsureOwnedTripAsync(
                actorId,
                request.TripId.Value,
                cancellationToken);

            throw new TripMatchUnavailableException();
        }

        var cursor = request.Cursor is null
            ? null
            : _ordering.ReadCursor(actorId, request);

        var travelers =
            _projection.QueryDiscoverableTravelers(actorId);

        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
        {
            string term = request.SearchTerm.Trim();

            travelers = travelers.Where(
                traveler => traveler.DisplayName.Contains(term));
        }

        if (!string.IsNullOrWhiteSpace(request.Country))
        {
            string country =
                request.Country.Trim().ToUpperInvariant();

            travelers = travelers.Where(
                traveler => traveler.CountryCode == country);
        }

        // VerifiedOnly is an opt-in restriction.
        if (request.VerifiedOnly == true)
        {
            travelers = travelers.Where(
                traveler => traveler.EmailVerified);
        }

        var visibleInterests =
            _projection.QueryVisibleInterests(
                actorId,
                allowExistingRelationship: false);

        await _projection.EnsureActiveInterestIdsAsync(
            request.InterestIds, cancellationToken);

        if (request.InterestIds.Count > 0)
        {
            var selected = request.InterestIds.ToArray();

            var matchingTravelerIds = visibleInterests
                .Where(interest =>
                    selected.Contains(interest.InterestId))
                .Select(interest => interest.UserId);

            travelers = travelers.Where(traveler =>
                matchingTravelerIds.Contains(traveler.UserId));
        }

        // Full visible interest sets remain unchanged
        // for Jaccard percentage calculation.

        var actorInterests =
            await _projection.GetActorInterestsAsync(
                actorId, cancellationToken);

        var travelerRows = await travelers
            .ToListAsync(cancellationToken);

        var interestRows = await
            (from interest in visibleInterests
             join traveler in travelers
                 on interest.UserId equals traveler.UserId
             select interest)
            .Distinct()
            .ToListAsync(cancellationToken);

        var interestLookup = interestRows
            .ToLookup(interest => interest.UserId);

        var candidates = new List<SearchCandidate>();

        foreach (var traveler in travelerRows)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var interests = interestLookup[traveler.UserId]
                .ToArray();

            var match =
                ConnectMeInterestMatchMapper.CalculateAndMap(
                    actorId,
                    traveler.UserId,
                    actorInterests,
                    interests);

            if (request.MinimumMatchPercentage.HasValue &&
                (!match.MatchPercentage.HasValue ||
                 match.MatchPercentage.Value <
                    request.MinimumMatchPercentage.Value))
            {
                continue;
            }

            candidates.Add(new SearchCandidate(
                traveler.UserId,
                traveler.DisplayName,
                traveler.CountryCode,
                traveler.EmailVerified,
                interests.Select(interest => interest.Name)
                    .Distinct()
                    .OrderBy(name => name, StringComparer.Ordinal)
                    .ToArray(),
                match));
        }

        var ordered =
            ConnectMeDiscoveryOrderingPolicy.Order(
                candidates, GetOrderingKey);

        IEnumerable<SearchCandidate> continuation = ordered;

        if (cursor is not null)
        {
            continuation = continuation.Where(candidate =>
                ConnectMeDiscoveryOrderingPolicy.IsAfterCursor(
                    GetOrderingKey(candidate), cursor));
        }

        var page = continuation
            .Take(request.Limit + 1)
            .ToArray();

        bool hasMore = page.Length > request.Limit;

        var returned = page
            .Take(request.Limit)
            .ToArray();

        await _projection.EnsureEligibleActorAsync(
            actorId, cancellationToken);

        // Recheck the returned profiles against current
        // eligibility, visibility and bilateral blocking.
        var returnedIds = returned
            .Select(candidate => candidate.UserId)
            .ToArray();

        await _projection.EnsureActiveInterestIdsAsync(
            request.InterestIds, cancellationToken);

        var stillVisible = await travelers
            .Where(traveler =>
                returnedIds.Contains(traveler.UserId))
            .Select(traveler => traveler.UserId)
            .ToListAsync(cancellationToken);

        if (stillVisible.Count != returnedIds.Length)
        {
            throw new UnauthorizedAccessException(
                "Discovery eligibility changed. Retry the search.");
        }

        string? nextCursor = hasMore
            ? _ordering.CreateCursor(
                actorId,
                request,
                GetOrderingKey(returned[^1]))
            : null;

        return new SearchResult(
            returned, nextCursor, hasMore);
    }

    public async Task<ProfileResult?> GetProfileAsync(
        Guid actorId,
        Guid travelerId,
        CancellationToken cancellationToken = default)
    {
        TravelerDiscoveryValidator.ValidateTravelerProfile(
            actorId, travelerId);

        var profile =
            await _projection.GetAuthorizedProfileAsync(
                actorId, travelerId, cancellationToken);

        if (profile is null)
            return null;

        var actorInterests =
            await _projection.GetActorInterestsAsync(
                actorId, cancellationToken);

        var interests =
            await _projection.QueryVisibleInterests(
                    actorId,
                    allowExistingRelationship: true)
                .Where(interest =>
                    interest.UserId == travelerId)
                .Distinct()
                .ToListAsync(cancellationToken);

        var match =
            ConnectMeInterestMatchMapper.CalculateAndMap(
                actorId,
                travelerId,
                actorInterests,
                interests);

        profile = await _projection.GetAuthorizedProfileAsync(
            actorId, travelerId, cancellationToken);

        if (profile is null)
            return null;

        return new ProfileResult(
            profile.UserId,
            profile.DisplayName,
            profile.CountryCode,
            profile.Bio,
            profile.EmailVerified,
            interests.Select(interest => interest.Name)
                .Distinct()
                .OrderBy(name => name, StringComparer.Ordinal)
                .ToArray(),
            match);
    }
}
