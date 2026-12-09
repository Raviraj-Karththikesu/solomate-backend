using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Repositories.ConnectMe;

namespace Solo_Mate_backend.Services.ConnectMe;

// Development-only, explicit per-trip consent. No schema change; restarting the
// host clears all grants. Never use ordinary discovery as trip-sharing consent.
public sealed class TripMatchConsentStore
{
    public sealed record Grant(Guid UserId, Guid TripId, string TripVersion,
        string PreferenceVersion, DateTimeOffset ExpiresAt);
    private readonly object _gate = new();
    private readonly Dictionary<Guid, Grant> _grants = new();

    public Grant? Get(Guid userId)
    {
        lock (_gate)
        {
            Prune();
            return _grants.GetValueOrDefault(userId);
        }
    }
    public Grant[] Snapshot()
    {
        lock (_gate) { Prune(); return _grants.Values.ToArray(); }
    }
    public void Set(Grant grant)
    {
        lock (_gate)
        {
            Prune();
            if (!_grants.ContainsKey(grant.UserId) && _grants.Count >= 200)
                throw new NotSupportedException("Trip Match capacity reached.");
            _grants[grant.UserId] = grant;
        }
    }
    public void Remove(Guid userId) { lock (_gate) _grants.Remove(userId); }
    public bool IsCurrent(Grant grant)
    {
        lock (_gate)
        {
            Prune();
            return _grants.TryGetValue(grant.UserId, out var current) && ReferenceEquals(grant, current);
        }
    }
    private void Prune()
    {
        var now = DateTimeOffset.UtcNow;
        foreach (var id in _grants.Where(x => x.Value.ExpiresAt <= now).Select(x => x.Key).ToArray())
            _grants.Remove(id);
    }
}

public sealed class TripMatchService(AppDbContext db,
    ConnectMeDiscoveryProjectionRepository projection, TripMatchConsentStore consents)
{
    public sealed record OwnTrip(Guid TripId, string Title, string District, DateOnly StartDate, DateOnly EndDate);
    public sealed record State(IReadOnlyList<OwnTrip> Trips, bool DiscoveryEnabled, Guid? SharedTripId, DateTimeOffset? ExpiresAt);
    public sealed record ConsentRequest(Guid TripId);
    public sealed record Match(Guid UserId, string FullName, string Country, bool EmailVerified,
        int Score, int SharedInterestCount, int SharedAttractionCount);
    public sealed record Results(Guid TripId, IReadOnlyList<Match> Travelers, bool HasMore);
    private static DateOnly Today => DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromMinutes(330)).DateTime);
    private IQueryable<Trip> EligibleTrips()
    {
        var today = Today;
        return db.Trips.AsNoTracking().Where(t => !t.IsDeleted && t.Status == "Saved" && t.StartDate >= today);
    }
    private async Task<DiscoveryPreference?> Preference(Guid userId, CancellationToken ct) =>
        await db.DiscoveryPreferences.AsNoTracking().SingleOrDefaultAsync(p => p.UserId == userId && p.DiscoveryEnabled, ct);
    private static bool Valid(TripMatchConsentStore.Grant grant, Trip trip, DiscoveryPreference pref) =>
        trip.TripId == grant.TripId && trip.UserId == grant.UserId && pref.UserId == grant.UserId &&
        pref.DiscoveryEnabled && grant.TripVersion == Convert.ToBase64String(trip.RowVersion) &&
        grant.PreferenceVersion == Convert.ToBase64String(pref.RowVersion);

    public async Task<State> GetStateAsync(Guid actor, CancellationToken ct)
    {
        await projection.EnsureEligibleActorAsync(actor, ct);
        var pref = await Preference(actor, ct);
        var grant = consents.Get(actor);
        var trips = await (from t in EligibleTrips()
                           join d in db.Districts.AsNoTracking() on t.DistrictId equals d.DistrictId
                           where t.UserId == actor && d.IsActive
                           orderby t.StartDate, t.TripId
                           select new OwnTrip(t.TripId, t.Title, d.Name, t.StartDate, t.EndDate))
            .ToListAsync(ct);
        var shared = grant is null ? null : await EligibleTrips().SingleOrDefaultAsync(t => t.TripId == grant.TripId && t.UserId == actor, ct);
        bool valid = grant is not null && shared is not null && pref is not null && Valid(grant, shared, pref) &&
            trips.Any(t => t.TripId == grant.TripId) && consents.IsCurrent(grant);
        return new State(trips, pref is not null, valid ? grant!.TripId : null, valid ? grant!.ExpiresAt : null);
    }
    public async Task<State> EnableAsync(Guid actor, ConsentRequest request, CancellationToken ct)
    {
        await projection.EnsureEligibleActorAsync(actor, ct);
        if (request.TripId == Guid.Empty) throw new ValidationException("Select a saved trip.");
        var pref = await Preference(actor, ct) ?? throw new UnauthorizedAccessException();
        var trip = await EligibleTrips().SingleOrDefaultAsync(t => t.UserId == actor && t.TripId == request.TripId &&
            db.Districts.Any(d => d.DistrictId == t.DistrictId && d.IsActive), ct) ?? throw new UnauthorizedAccessException();
        consents.Set(new(actor, trip.TripId, Convert.ToBase64String(trip.RowVersion),
            Convert.ToBase64String(pref.RowVersion), DateTimeOffset.UtcNow.AddHours(2)));
        return await GetStateAsync(actor, ct);
    }
    public async Task DisableAsync(Guid actor, CancellationToken ct)
    {
        // Revocation is safe even if discovery was disabled or the trip was deleted.
        consents.Remove(actor);
        await projection.EnsureEligibleActorAsync(actor, ct);
    }
    public async Task<Results> SearchAsync(Guid actor, Guid tripId, CancellationToken ct)
    {
        await projection.EnsureEligibleActorAsync(actor, ct);
        var grant = consents.Get(actor);
        var pref = await Preference(actor, ct);
        var mine = await EligibleTrips().SingleOrDefaultAsync(t => t.UserId == actor && t.TripId == tripId &&
            db.Districts.Any(d => d.DistrictId == t.DistrictId && d.IsActive), ct);
        if (grant is null || pref is null || mine is null || !Valid(grant, mine, pref))
            throw new UnauthorizedAccessException("Enable matching for your own eligible trip first.");

        var grants = consents.Snapshot().Where(g => g.UserId != actor).ToDictionary(g => g.UserId);
        var ids = grants.Values.Select(g => g.TripId).ToArray();
        var visible = projection.QueryDiscoverableTravelers(actor);
        // Query only expressly opted-in trips; never read another user's notes,
        // coordinates, route schedule or private trip title into the response.
        var candidates = await (from t in EligibleTrips()
                                join p in visible on t.UserId equals p.UserId
                                join dp in db.DiscoveryPreferences.AsNoTracking() on t.UserId equals dp.UserId
                                where ids.Contains(t.TripId) && dp.DiscoveryEnabled && t.DistrictId == mine.DistrictId &&
                                    t.StartDate <= mine.EndDate && t.EndDate >= mine.StartDate
                                select new { t.TripId, t.UserId, t.RowVersion, PreferenceVersion = dp.RowVersion,
                                    p.DisplayName, p.CountryCode, p.EmailVerified }).ToListAsync(ct);
        var valid = candidates.Where(x => grants.TryGetValue(x.UserId, out var g) && g.TripId == x.TripId &&
            g.TripVersion == Convert.ToBase64String(x.RowVersion) && g.PreferenceVersion == Convert.ToBase64String(x.PreferenceVersion) &&
            consents.IsCurrent(g)).ToArray();
        var tripIds = valid.Select(x => x.TripId).Append(mine.TripId).ToArray();
        var interests = (await (from a in db.ActivitySelections.AsNoTracking()
                               join i in db.Interests.AsNoTracking() on a.InterestId equals i.InterestId
                               where tripIds.Contains(a.TripId) && i.IsActive
                               select new { a.TripId, a.InterestId }).ToListAsync(ct)).ToLookup(a => a.TripId, a => a.InterestId);
        var places = (await db.TripStops.AsNoTracking().Where(s => tripIds.Contains(s.TripId))
            .Select(s => new { s.TripId, s.AttractionId }).ToListAsync(ct)).ToLookup(s => s.TripId, s => s.AttractionId);
        var scores = valid.Select(x =>
        {
            var a = Compare(interests[mine.TripId], interests[x.TripId], 20);
            var b = Compare(places[mine.TripId], places[x.TripId], 10);
            return new Match(x.UserId, x.DisplayName, x.CountryCode, x.EmailVerified, 70 + a.Points + b.Points, a.Shared, b.Shared);
        }).OrderByDescending(x => x.Score).ThenBy(x => x.UserId).ToArray();
        // Recheck privacy, ownership and versions before returning any results.
        await projection.EnsureEligibleActorAsync(actor, ct);
        var currentMine = await EligibleTrips().SingleOrDefaultAsync(t => t.TripId == tripId && t.UserId == actor &&
            db.Districts.Any(d => d.DistrictId == t.DistrictId && d.IsActive), ct);
        var currentPref = await Preference(actor, ct);
        if (currentMine is null || currentPref is null || !Valid(grant, currentMine, currentPref) || !consents.IsCurrent(grant))
            throw new UnauthorizedAccessException();
        var stillVisible = await (from t in EligibleTrips()
                                  join p in visible on t.UserId equals p.UserId
                                  join dp in db.DiscoveryPreferences.AsNoTracking() on t.UserId equals dp.UserId
                                  where ids.Contains(t.TripId) && dp.DiscoveryEnabled && t.DistrictId == currentMine.DistrictId &&
                                      t.StartDate <= currentMine.EndDate && t.EndDate >= currentMine.StartDate
                                  select new { t.TripId, t.UserId, t.RowVersion, PreferenceVersion = dp.RowVersion }).ToListAsync(ct);
        var allowed = stillVisible.Where(x => grants.TryGetValue(x.UserId, out var g) && g.TripId == x.TripId &&
            g.TripVersion == Convert.ToBase64String(x.RowVersion) && g.PreferenceVersion == Convert.ToBase64String(x.PreferenceVersion) &&
            consents.IsCurrent(g)).Select(x => x.UserId).ToHashSet();
        if (!consents.IsCurrent(grant)) throw new UnauthorizedAccessException();
        var returned = scores.Where(s => allowed.Contains(s.UserId) && consents.IsCurrent(grants[s.UserId])).ToArray();
        return new Results(tripId, returned.Take(50).ToArray(), returned.Length > 50);
    }
    // Jaccard overlap: two empty sets do not count as a match.
    public static (int Points, int Shared) Compare(IEnumerable<Guid> first, IEnumerable<Guid> second, int weight)
    {
        var a = first.ToHashSet(); var b = second.ToHashSet();
        int shared = a.Intersect(b).Count(); int union = a.Union(b).Count();
        return (union == 0 ? 0 : (int)Math.Round(weight * (double)shared / union, MidpointRounding.AwayFromZero), shared);
    }
}
