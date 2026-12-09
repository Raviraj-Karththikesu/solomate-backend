using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.Repositories.ConnectMe;
using Solo_Mate_backend.Services.Authentication;

namespace Solo_Mate_backend.Controllers.ConnectMe;

// Deliberately separate from existing approximate Near Me and Trip Match routes.
[NonController, ApiController, ConnectMeApi]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Authorize(Roles = AuthConstants.Roles.Traveler)]
[Route("api/v1/connect-me/near-me/live")]
public sealed class NearMeLiveController(
    AppDbContext db,
    ConnectMeDiscoveryProjectionRepository discovery,
    NearMeLiveStore store) : ControllerBase
{
    public sealed record UpdateRequest(Guid SessionId, bool SharePreciseLocation,
        double Latitude, double Longitude, double AccuracyMeters, double RadiusKm);

    [HttpPut]
    public async Task<IActionResult> Update([FromBody] UpdateRequest request, CancellationToken ct)
    {
        var actor = ConnectMeApiAttribute.GetActor(User);
        await discovery.EnsureEligibleActorAsync(actor, ct);
        if (request.SessionId == Guid.Empty || !request.SharePreciseLocation ||
            !double.IsFinite(request.Latitude) || request.Latitude is < -90 or > 90 ||
            !double.IsFinite(request.Longitude) || request.Longitude is < -180 or > 180 ||
            !double.IsFinite(request.AccuracyMeters) || request.AccuracyMeters is < 0 or > 10000 ||
            !double.IsFinite(request.RadiusKm) || request.RadiusKm is < 1 or > 25)
            throw new ValidationException("Invalid live location or radius.");

        if (!await db.DiscoveryPreferences.AsNoTracking().AnyAsync(p =>
                p.UserId == actor && p.DiscoveryEnabled && p.NearMeEnabled, ct) ||
            !await db.Profiles.AsNoTracking().AnyAsync(p => p.UserId == actor, ct))
        {
            store.RemoveAll(actor);
            return StatusCode(403, new { message = "Enable discovery and Near Me before sharing." });
        }

        var now = DateTimeOffset.UtcNow;
        var own = new NearMeLiveStore.Fix(actor, request.SessionId, request.Latitude,
            request.Longitude, request.AccuracyMeters, now.AddSeconds(60));
        if (!store.TryUpdate(own)) return StatusCode(503, new { message = "Live map is busy. Retry shortly." });

        var candidates = store.Snapshot()
            .Where(x => x.UserId != actor)
            .Select(x => new { Fix = x, DistanceKm = Distance(own, x) })
            .Where(x => x.DistanceKm <= request.RadiusKm)
            .OrderBy(x => x.DistanceKm).ToArray();
        var ids = candidates.Select(x => x.Fix.UserId).ToArray();
        // Reuse the approved visibility query (active traveler, profile, discovery,
        // bilateral blocks and account restrictions). Honor the Near Me preference too.
        var allowed = ids.Length == 0
            ? new Dictionary<Guid, ConnectMeDiscoveryProjectionRepository.PublicTravelerProjection>()
            : await discovery.QueryDiscoverableTravelers(actor)
            .Where(p => ids.Contains(p.UserId) && db.DiscoveryPreferences.Any(d =>
                d.UserId == p.UserId && d.NearMeEnabled))
            .ToDictionaryAsync(p => p.UserId, ct);
        await discovery.EnsureEligibleActorAsync(actor, ct);
        if (!await db.DiscoveryPreferences.AsNoTracking().AnyAsync(p =>
                p.UserId == actor && p.DiscoveryEnabled && p.NearMeEnabled, ct) ||
            !store.IsCurrent(own))
            return StatusCode(403, new { message = "Live sharing has ended." });

        // Do not return a fix that was revoked, replaced or expired during the DB query.
        var visible = candidates.Where(x => allowed.ContainsKey(x.Fix.UserId) && store.IsCurrent(x.Fix))
            .Take(200).Select(x => new
            {
                userId = x.Fix.UserId,
                fullName = allowed[x.Fix.UserId].DisplayName,
                country = allowed[x.Fix.UserId].CountryCode,
                emailVerified = allowed[x.Fix.UserId].EmailVerified,
                latitude = x.Fix.Latitude,
                longitude = x.Fix.Longitude,
                accuracyMeters = x.Fix.AccuracyMeters,
                distanceKm = Math.Round(x.DistanceKm, 2),
                expiresAtUtc = x.Fix.ExpiresAtUtc
            }).ToArray();
        return Ok(new { travelers = visible });
    }

    [HttpDelete("{sessionId:guid}")]
    public IActionResult Stop(Guid sessionId)
    {
        store.Remove(ConnectMeApiAttribute.GetActor(User), sessionId);
        return NoContent();
    }

    private static double Distance(NearMeLiveStore.Fix a, NearMeLiveStore.Fix b)
    {
        const double radians = Math.PI / 180;
        var dlat = (b.Latitude - a.Latitude) * radians;
        var dlng = (b.Longitude - a.Longitude) * radians;
        var h = Math.Pow(Math.Sin(dlat / 2), 2) + Math.Cos(a.Latitude * radians) *
            Math.Cos(b.Latitude * radians) * Math.Pow(Math.Sin(dlng / 2), 2);
        return 6371 * 2 * Math.Asin(Math.Sqrt(Math.Clamp(h, 0, 1)));
    }
}

// Single-host development implementation: no database history, no GPS logs.
// Expired fixes are never returned and are physically swept every 15 seconds.
public sealed class NearMeLiveStore : IDisposable
{
    public sealed record Fix(Guid UserId, Guid SessionId, double Latitude,
        double Longitude, double AccuracyMeters, DateTimeOffset ExpiresAtUtc);
    private readonly object gate = new();
    private readonly Dictionary<Guid, Fix> fixes = new();
    private readonly Timer timer;

    public NearMeLiveStore() => timer = new Timer(_ => { lock (gate) Sweep(); },
        null, TimeSpan.FromSeconds(15), TimeSpan.FromSeconds(15));

    private void Sweep()
    {
        var now = DateTimeOffset.UtcNow;
        foreach (var key in fixes.Where(p => p.Value.ExpiresAtUtc <= now).Select(p => p.Key).ToArray())
            fixes.Remove(key);
    }

    public bool TryUpdate(Fix fix)
    {
        lock (gate)
        {
            Sweep();
            if (fixes.Count >= 5000 && !fixes.ContainsKey(fix.UserId)) return false;
            fixes[fix.UserId] = fix;
            return true;
        }
    }
    public Fix[] Snapshot() { lock (gate) { Sweep(); return fixes.Values.ToArray(); } }
    public bool IsCurrent(Fix fix)
    {
        lock (gate) return fix.ExpiresAtUtc > DateTimeOffset.UtcNow &&
            fixes.TryGetValue(fix.UserId, out var current) && ReferenceEquals(current, fix);
    }
    public void Remove(Guid user, Guid session)
    {
        lock (gate) if (fixes.TryGetValue(user, out var current) && current.SessionId == session)
            fixes.Remove(user);
    }
    public void RemoveAll(Guid user) { lock (gate) fixes.Remove(user); }
    public void Dispose() { timer.Dispose(); lock (gate) fixes.Clear(); }
}
