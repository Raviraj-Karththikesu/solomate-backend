using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Repositories.ConnectMe;

namespace Solo_Mate_backend.Services.ConnectMe;

// Development only. Store coarse cells, not device coordinates or location history.
// A fixed 15-minute window prevents rapid area changes, even after revocation.
public sealed class NearMeConsentStore
{
    public sealed record Grant(Guid UserId, int LatitudeCell, int LongitudeCell,
        string PreferenceVersion, DateTimeOffset ExpiresAt);
    private sealed record Entry(Grant Grant, bool Revoked);
    private readonly object _gate = new();
    private readonly Dictionary<Guid, Entry> _entries = new();
    public static bool ValidCell(int lat, int lng) => lat >= 0 && lat < 1800 && lng >= 0 && lng < 3600;
    private void Prune(DateTimeOffset now)
    {
        foreach (var id in _entries.Where(x => x.Value.Grant.ExpiresAt <= now).Select(x => x.Key).ToArray())
            _entries.Remove(id);
    }
    public Grant Start(Guid userId, int lat, int lng, string version, DateTimeOffset now)
    {
        if (!ValidCell(lat, lng)) throw new ValidationException("Invalid approximate area.");
        lock (_gate)
        {
            Prune(now);
            if (_entries.ContainsKey(userId)) throw new ValidationException("An area can be shared only once per window.");
            if (_entries.Count >= 200) throw new NotSupportedException("Near Me capacity reached.");
            var grant = new Grant(userId, lat, lng, version, now.AddMinutes(15));
            _entries[userId] = new Entry(grant, false);
            return grant;
        }
    }
    public (Grant? Active, DateTimeOffset? RetryAt) Get(Guid userId, DateTimeOffset now)
    {
        lock (_gate)
        {
            Prune(now);
            return _entries.TryGetValue(userId, out var entry)
                ? (entry.Revoked ? null : entry.Grant, entry.Grant.ExpiresAt) : (null, null);
        }
    }
    public Grant[] SameArea(Grant actor, DateTimeOffset now)
    {
        lock (_gate)
        {
            Prune(now);
            return _entries.Values.Where(e => !e.Revoked && e.Grant.UserId != actor.UserId &&
                e.Grant.LatitudeCell == actor.LatitudeCell && e.Grant.LongitudeCell == actor.LongitudeCell)
                .Select(e => e.Grant).ToArray();
        }
    }
    public bool IsCurrent(Grant grant, DateTimeOffset now) => ReferenceEquals(Get(grant.UserId, now).Active, grant);
    public void Revoke(Guid userId, DateTimeOffset now)
    {
        lock (_gate)
        {
            Prune(now);
            if (_entries.TryGetValue(userId, out var entry))
                // Retain only a cooldown marker, not the former area.
                _entries[userId] = new Entry(entry.Grant with { LatitudeCell = -1, LongitudeCell = -1, PreferenceVersion = "" }, true);
        }
    }
}

public sealed class NearMeService(AppDbContext db, ConnectMeDiscoveryProjectionRepository projection,
    NearMeConsentStore consents)
{
    public sealed record ConsentRequest(int? LatitudeCell, int? LongitudeCell);
    public sealed record State(bool DiscoveryEnabled, DateTimeOffset? ExpiresAt, DateTimeOffset? RetryAt,
        int? LatitudeCell = null, int? LongitudeCell = null);
    public sealed record Traveler(Guid UserId, string FullName, string Country, bool EmailVerified);
    public sealed record Results(IReadOnlyList<Traveler> Travelers, bool HasMore);
    private static DateTimeOffset Now => DateTimeOffset.UtcNow;
    private Task<DiscoveryPreference?> Preference(Guid actor, CancellationToken ct) => db.DiscoveryPreferences.AsNoTracking()
        .SingleOrDefaultAsync(p => p.UserId == actor && p.DiscoveryEnabled, ct);
    private static bool Valid(NearMeConsentStore.Grant? grant, DiscoveryPreference? pref) => grant is not null && pref is not null &&
        grant.UserId == pref.UserId && pref.DiscoveryEnabled && grant.PreferenceVersion == Convert.ToBase64String(pref.RowVersion);

    public async Task<State> GetStateAsync(Guid actor, CancellationToken ct)
    {
        await projection.EnsureEligibleActorAsync(actor, ct);
        var pref = await Preference(actor, ct);
        var (grant, retry) = consents.Get(actor, Now);
        // Return only the authenticated caller's own consented grid, never another user's position.
        var active = Valid(grant, pref) && consents.IsCurrent(grant!, Now) ? grant : null;
        return new State(pref is not null, active?.ExpiresAt, retry, active?.LatitudeCell, active?.LongitudeCell);
    }
    public async Task<State> EnableAsync(Guid actor, ConsentRequest request, CancellationToken ct)
    {
        await projection.EnsureEligibleActorAsync(actor, ct);
        var pref = await Preference(actor, ct) ?? throw new UnauthorizedAccessException();
        if (!request.LatitudeCell.HasValue || !request.LongitudeCell.HasValue) throw new ValidationException("Choose an approximate area.");
        consents.Start(actor, request.LatitudeCell.Value, request.LongitudeCell.Value, Convert.ToBase64String(pref.RowVersion), Now);
        return await GetStateAsync(actor, ct);
    }
    public async Task DisableAsync(Guid actor, CancellationToken ct)
    {
        consents.Revoke(actor, Now);
        await projection.EnsureEligibleActorAsync(actor, ct);
    }
    public async Task<Results> SearchAsync(Guid actor, CancellationToken ct)
    {
        await projection.EnsureEligibleActorAsync(actor, ct);
        var pref = await Preference(actor, ct);
        var grant = consents.Get(actor, Now).Active;
        if (!Valid(grant, pref)) throw new UnauthorizedAccessException();
        var candidates = consents.SameArea(grant!, Now).ToDictionary(g => g.UserId);
        var ids = candidates.Keys.ToArray();
        var visible = projection.QueryDiscoverableTravelers(actor);
        var rows = await (from p in visible
                          join dp in db.DiscoveryPreferences.AsNoTracking() on p.UserId equals dp.UserId
                          where ids.Contains(p.UserId) && dp.DiscoveryEnabled
                          select new { p.UserId, p.DisplayName, p.CountryCode, p.EmailVerified, dp.RowVersion }).ToListAsync(ct);
        await projection.EnsureEligibleActorAsync(actor, ct);
        if (!Valid(grant, await Preference(actor, ct)) || !consents.IsCurrent(grant!, Now)) throw new UnauthorizedAccessException();
        var stillVisible = await (from p in visible
                                  join dp in db.DiscoveryPreferences.AsNoTracking() on p.UserId equals dp.UserId
                                  where ids.Contains(p.UserId) && dp.DiscoveryEnabled
                                  select new { p.UserId, dp.RowVersion }).ToListAsync(ct);
        var allowed = stillVisible.Where(p => candidates.TryGetValue(p.UserId, out var other) &&
                other.PreferenceVersion == Convert.ToBase64String(p.RowVersion) && consents.IsCurrent(other, Now))
            .Select(p => p.UserId).ToHashSet();
        if (!consents.IsCurrent(grant!, Now)) throw new UnauthorizedAccessException();
        var result = rows.Where(p => allowed.Contains(p.UserId) && candidates.TryGetValue(p.UserId, out var other) &&
                other.PreferenceVersion == Convert.ToBase64String(p.RowVersion) && consents.IsCurrent(other, Now))
            .OrderBy(p => p.UserId).Select(p => new Traveler(p.UserId, p.DisplayName, p.CountryCode, p.EmailVerified)).ToArray();
        return new Results(result.Take(50).ToArray(), result.Length > 50);
    }
}
