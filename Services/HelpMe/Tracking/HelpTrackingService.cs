
using System.Collections.Concurrent;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Hubs;
using Solo_Mate_backend.Services.HelpMe.Application;

namespace Solo_Mate_backend.Services.HelpMe.Tracking;

/// <summary>One GPS reading and, when the helper's navigation changed, the route.</summary>
public sealed class HelpTrackingRequestDto
{
    public double? Latitude { get; init; }
    public double? Longitude { get; init; }
    public double? AccuracyMeters { get; init; }
    public double? HeadingDegrees { get; init; }
    public double? SpeedMetersPerSecond { get; init; }

    /// <summary>Progress from the navigation session; the server never calls a routing API per update.</summary>
    public int? RemainingMeters { get; init; }
    public int? RemainingSeconds { get; init; }

    /// <summary>Sent only when the route changes; kept until replaced.</summary>
    public string? RoutePolyline { get; init; }
    public int? RouteDistanceMeters { get; init; }
    public int? RouteDurationSeconds { get; init; }
}

public sealed class HelpTrackingResponseDto
{
    public Guid AssignmentId { get; init; }

    /// <summary>True only while the helper is on the way. Arrived, cancelled or closed assignments are inactive.</summary>
    public bool Active { get; init; }
    public string Status { get; init; } = string.Empty;

    public double? Latitude { get; init; }
    public double? Longitude { get; init; }
    public double? AccuracyMeters { get; init; }
    public double? HeadingDegrees { get; init; }
    public DateTimeOffset? UpdatedAt { get; init; }
    public int? AgeSeconds { get; init; }

    /// <summary>No update for longer than the stale threshold (the client shows an offline state).</summary>
    public bool IsStale { get; init; }

    public int? RemainingMeters { get; init; }
    public int? RemainingSeconds { get; init; }
    public DateTimeOffset? EstimatedArrivalUtc { get; init; }

    public string? RoutePolyline { get; init; }
    public int? RouteDistanceMeters { get; init; }
    public int? RouteDurationSeconds { get; init; }
}

/// <summary>
/// Where the assigned helper is going: the traveler's exact point, for in-app navigation only.
/// </summary>
public sealed class HelpDestinationResponseDto
{
    public Guid AssignmentId { get; init; }
    public double Latitude { get; init; }
    public double Longitude { get; init; }
    public string? LocationLabel { get; init; }
    public DateTimeOffset? LocationCapturedAt { get; init; }
}

public sealed record HelpRequesterLocationUpdate(bool Enabled, double? Latitude, double? Longitude,
    double? AccuracyMeters, DateTimeOffset? CapturedAt, bool AllowGoogleNavigation = false);

public sealed record HelpRequesterPosition(double Latitude, double Longitude, double AccuracyMeters,
    DateTimeOffset CapturedAt, DateTimeOffset ExpiresAt, bool AllowGoogleNavigation);

public sealed record HelpCoarseArea(double Latitude, double Longitude, DateTimeOffset ExpiresAt);

public interface IHelpTrackingService
{
    Task<HelpRequesterPosition?> RequesterPositionAsync(Guid userId, Guid assignmentId, CancellationToken ct);
    Task SetRequesterPositionAsync(Guid userId, Guid assignmentId, HelpRequesterLocationUpdate update, CancellationToken ct);

    /// <summary>
    /// The traveler's exact point, only for the assigned helper, only while the assignment is
    /// Assigned or On the way, and only if the traveler consented to share their location.
    /// </summary>
    Task<HelpDestinationResponseDto> GetDestinationAsync(Guid userId, Guid assignmentId, CancellationToken ct);

    Task<HelpTrackingResponseDto> UpdateAsync(Guid userId, Guid assignmentId, HelpTrackingRequestDto request, CancellationToken ct);

    Task<HelpTrackingResponseDto> GetAsync(Guid userId, Guid assignmentId, CancellationToken ct);

    /// <summary>True when the user is the assigned helper or the requester of a live (on the way) assignment.</summary>
    Task<bool> CanFollowAsync(Guid userId, Guid assignmentId, CancellationToken ct);
}

/// <summary>
/// Latest helper position per assignment, in memory only. Live positions are
/// ephemeral and deliberately never written to the database; the entry is
/// dropped as soon as the assignment stops being "on the way". A multi-instance
/// deployment would need a shared store.
/// </summary>
public sealed class HelpTrackingStore
{
    public sealed record Entry(
        double Latitude,
        double Longitude,
        double? AccuracyMeters,
        double? HeadingDegrees,
        DateTimeOffset UpdatedAt,
        int? RemainingMeters,
        int? RemainingSeconds,
        string? RoutePolyline,
        int? RouteDistanceMeters,
        int? RouteDurationSeconds);

    private readonly ConcurrentDictionary<Guid, Entry> _entries = new();
    private readonly ConcurrentDictionary<Guid, HelpRequesterPosition> _requesterPoints = new();
    private readonly ConcurrentDictionary<Guid, HelpCoarseArea> _helperAreas = new();

    public void SetRequester(Guid id, HelpRequesterPosition? point, DateTimeOffset now)
    {
        foreach (var pair in _requesterPoints)
            if (pair.Value.ExpiresAt <= now) ((ICollection<KeyValuePair<Guid, HelpRequesterPosition>>)_requesterPoints).Remove(pair);
        if (point is null) _requesterPoints.TryRemove(id, out _);
        else _requesterPoints[id] = point;
    }

    public HelpRequesterPosition? GetRequester(Guid id, DateTimeOffset now)
    {
        if (!_requesterPoints.TryGetValue(id, out var point)) return null;
        if (point.ExpiresAt > now) return point;
        ((ICollection<KeyValuePair<Guid, HelpRequesterPosition>>)_requesterPoints).Remove(new(id, point));
        return null;
    }

    public void SetHelperArea(Guid id, double? lat, double? lng, bool allowed, DateTimeOffset now)
    {
        foreach (var pair in _helperAreas)
            if (pair.Value.ExpiresAt <= now) ((ICollection<KeyValuePair<Guid, HelpCoarseArea>>)_helperAreas).Remove(pair);
        if (!allowed || lat is null || lng is null || !double.IsFinite(lat.Value) || !double.IsFinite(lng.Value))
        { _helperAreas.TryRemove(id, out _); return; }
        // Fixed ~2 km cells: never expose an individual's precise pre-match point.
        _helperAreas[id] = new HelpCoarseArea(
            Math.Clamp(Math.Floor(lat.Value / .02) * .02 + .01, -90, 90),
            Math.Clamp(Math.Floor(lng.Value / .02) * .02 + .01, -180, 180), now.AddSeconds(65));
    }

    public HelpCoarseArea? GetHelperArea(Guid id, DateTimeOffset now) =>
        _helperAreas.TryGetValue(id, out var area) && area.ExpiresAt > now ? area : null;


    public Entry? Get(Guid assignmentId) =>
        _entries.TryGetValue(assignmentId, out var entry) ? entry : null;

    public void Set(Guid assignmentId, Entry entry) => _entries[assignmentId] = entry;

    public void Clear(Guid assignmentId) => _entries.TryRemove(assignmentId, out _);
}

public sealed class HelpTrackingService(
    AppDbContext db,
    HelpTrackingStore store,
    IHubContext<ChatHub> hub,
    TimeProvider clock) : IHelpTrackingService
{
    public static readonly TimeSpan MinimumInterval = TimeSpan.FromSeconds(1);
    public static readonly TimeSpan StaleAfter = TimeSpan.FromSeconds(30);

    public static string Group(Guid assignmentId) => "helpme-tracking:" + assignmentId.ToString("D");

    private sealed record Access(Guid HelperUserId, Guid RequesterUserId, AssignmentStatus Status, HelpRequestStatus RequestStatus, bool LocationConsent);

    private async Task<Access?> LoadAsync(Guid assignmentId, CancellationToken ct) =>
        await (from assignment in db.HelpAssignments.AsNoTracking()
               join request in db.HelpRequests.AsNoTracking() on assignment.HelpRequestId equals request.Id
               where assignment.Id == assignmentId
               select new Access(assignment.HelperUserId, request.RequesterUserId, assignment.Status, request.Status, request.LocationSharingConsent))
            .FirstOrDefaultAsync(ct);

    public async Task<HelpDestinationResponseDto> GetDestinationAsync(
        Guid userId, Guid assignmentId, CancellationToken ct)
    {
        var row = await (from assignment in db.HelpAssignments.AsNoTracking()
                         join request in db.HelpRequests.AsNoTracking() on assignment.HelpRequestId equals request.Id
                         where assignment.Id == assignmentId
                         select new
                         {
                             assignment.HelperUserId,
                             assignment.Status,
                             RequestStatus = request.Status,
                             request.LocationSharingConsent,
                             request.Latitude,
                             request.Longitude,
                             request.LocationLabel,
                             request.LocationCapturedAt
                         })
            .FirstOrDefaultAsync(ct);

        // Anyone but the assigned helper gets the same answer as an unknown assignment.
        if (row is null || row.HelperUserId != userId) throw new HelpMeOperationException("NOT_FOUND");

        var access = await LoadAsync(assignmentId, ct);
        if (access is null || !await IsPairEligibleAsync(access, ct)) throw new HelpMeOperationException("NOT_FOUND");

        // Navigation ends at arrival, cancellation or completion: the point is no longer disclosed.
        var live = row.Status is AssignmentStatus.Assigned or AssignmentStatus.OnTheWay
                   && row.RequestStatus is HelpRequestStatus.Accepted or HelpRequestStatus.OnTheWay;
        if (!live)
            throw new HelpMeOperationException("INVALID_STATE",
                new Dictionary<string, string> { ["Destination"] = "NOT_ACTIVE" });

        // Without the traveler's consent, or without a point, there is nothing to navigate to.
        if (!row.LocationSharingConsent || row.Latitude is null || row.Longitude is null)
            throw new HelpMeOperationException("NOT_FOUND");

        return new HelpDestinationResponseDto
        {
            AssignmentId = assignmentId,
            Latitude = (double)row.Latitude.Value,
            Longitude = (double)row.Longitude.Value,
            LocationLabel = row.LocationLabel,
            LocationCapturedAt = row.LocationCapturedAt
        };
    }

    private async Task<bool> IsPairEligibleAsync(Access access, CancellationToken ct)
    {
        if (await db.Blocks.AsNoTracking().AnyAsync(b =>
            (b.BlockerId == access.HelperUserId && b.BlockedId == access.RequesterUserId) ||
            (b.BlockerId == access.RequesterUserId && b.BlockedId == access.HelperUserId), ct)) return false;
        if (await db.AccountRestrictions.AsNoTracking().AnyAsync(r => r.EndedAt == null &&
            (r.UserId == access.HelperUserId || r.UserId == access.RequesterUserId), ct)) return false;
        return await db.Users.AsNoTracking().CountAsync(u => u.IsActive &&
            (u.UserId == access.HelperUserId || u.UserId == access.RequesterUserId), ct) == 2;
    }

    public async Task<HelpRequesterPosition?> RequesterPositionAsync(Guid userId, Guid assignmentId, CancellationToken ct)
    {
        var access = await LoadAsync(assignmentId, ct);
        if (access is null || (access.HelperUserId != userId && access.RequesterUserId != userId))
            throw new HelpMeOperationException("NOT_FOUND");
        if (access.Status is not (AssignmentStatus.Assigned or AssignmentStatus.OnTheWay) ||
            access.RequestStatus is not (HelpRequestStatus.Accepted or HelpRequestStatus.OnTheWay) || !access.LocationConsent ||
            !await IsPairEligibleAsync(access, ct))
        { store.SetRequester(assignmentId, null, clock.GetUtcNow()); return null; }
        return store.GetRequester(assignmentId, clock.GetUtcNow());
    }

    public async Task SetRequesterPositionAsync(Guid userId, Guid assignmentId, HelpRequesterLocationUpdate update, CancellationToken ct)
    {
        var access = await LoadAsync(assignmentId, ct);
        if (access is null || access.RequesterUserId != userId) throw new HelpMeOperationException("NOT_FOUND");
        var now = clock.GetUtcNow();
        if (!update.Enabled) { store.SetRequester(assignmentId, null, now); return; }
        if (access.Status is not (AssignmentStatus.Assigned or AssignmentStatus.OnTheWay) ||
            access.RequestStatus is not (HelpRequestStatus.Accepted or HelpRequestStatus.OnTheWay) || !access.LocationConsent ||
            !await IsPairEligibleAsync(access, ct)) throw new HelpMeOperationException("INVALID_STATE");
        if (update.Latitude is not double lat || !double.IsFinite(lat) || lat is < -90 or > 90 ||
            update.Longitude is not double lng || !double.IsFinite(lng) || lng is < -180 or > 180 || (lat == 0 && lng == 0) ||
            update.AccuracyMeters is not double accuracy || !double.IsFinite(accuracy) || accuracy is < 0 or > 100000 ||
            update.CapturedAt is not DateTimeOffset captured || captured > now.AddSeconds(10) || captured < now.AddSeconds(-30))
            throw new HelpMeOperationException("VALIDATION_FAILED");
        store.SetRequester(assignmentId, new HelpRequesterPosition(lat, lng, accuracy, captured,
            now.AddSeconds(25), update.AllowGoogleNavigation), now);
    }

    public async Task<bool> CanFollowAsync(Guid userId, Guid assignmentId, CancellationToken ct)
    {
        var access = await LoadAsync(assignmentId, ct);

        return access is not null
            && access.Status == AssignmentStatus.OnTheWay
            && (access.HelperUserId == userId || access.RequesterUserId == userId)
            && await IsPairEligibleAsync(access, ct);
    }

    public async Task<HelpTrackingResponseDto> UpdateAsync(
        Guid userId, Guid assignmentId, HelpTrackingRequestDto request, CancellationToken ct)
    {
        // Only the assigned helper may publish; anyone else gets the same answer as an unknown assignment.
        var access = await LoadAsync(assignmentId, ct);
        if (access is null || access.HelperUserId != userId) throw new HelpMeOperationException("NOT_FOUND");

        Validate(request);

        // Tracking is on only while the helper is on the way. After Arrived, cancellation or closure
        // every update is rejected and the stored position is dropped.
        if (access.Status != AssignmentStatus.OnTheWay || access.RequestStatus != HelpRequestStatus.OnTheWay || !await IsPairEligibleAsync(access, ct))
        {
            store.Clear(assignmentId);
            throw new HelpMeOperationException("INVALID_STATE",
                new Dictionary<string, string> { ["Tracking"] = "NOT_ACTIVE" });
        }

        var now = clock.GetUtcNow();
        var previous = store.Get(assignmentId);
        if (previous is not null && now - previous.UpdatedAt < MinimumInterval)
            throw new HelpMeOperationException("TRACKING_TOO_FREQUENT");

        var entry = new HelpTrackingStore.Entry(
            request.Latitude!.Value, request.Longitude!.Value, request.AccuracyMeters, request.HeadingDegrees, now,
            request.RemainingMeters, request.RemainingSeconds,
            request.RoutePolyline ?? previous?.RoutePolyline,
            request.RoutePolyline is null ? previous?.RouteDistanceMeters : request.RouteDistanceMeters,
            request.RoutePolyline is null ? previous?.RouteDurationSeconds : request.RouteDurationSeconds);
        store.Set(assignmentId, entry);

        // Content-free: followers read the position over REST, so nothing private rides the event.
        await hub.Clients.Group(Group(assignmentId)).SendAsync("HelpMeTrackingChanged", ct);

        return Map(assignmentId, access.Status, entry, now);
    }

    public async Task<HelpTrackingResponseDto> GetAsync(Guid userId, Guid assignmentId, CancellationToken ct)
    {
        var access = await LoadAsync(assignmentId, ct);
        if (access is null || (access.HelperUserId != userId && access.RequesterUserId != userId))
            throw new HelpMeOperationException("NOT_FOUND");

        if (access.Status != AssignmentStatus.OnTheWay || access.RequestStatus != HelpRequestStatus.OnTheWay || !await IsPairEligibleAsync(access, ct))
        {
            // Arrived, cancelled or closed: sharing has stopped and no position is disclosed.
            store.Clear(assignmentId);

            return new HelpTrackingResponseDto
            {
                AssignmentId = assignmentId, Active = false, Status = access.Status.ToString()
            };
        }

        var entry = store.Get(assignmentId);

        return entry is null
            ? new HelpTrackingResponseDto
            {
                AssignmentId = assignmentId, Active = true, Status = access.Status.ToString(), IsStale = true
            }
            : Map(assignmentId, access.Status, entry, clock.GetUtcNow());
    }

    private static HelpTrackingResponseDto Map(
        Guid assignmentId, AssignmentStatus status, HelpTrackingStore.Entry entry, DateTimeOffset now)
    {
        var age = now - entry.UpdatedAt;

        return new HelpTrackingResponseDto
        {
            AssignmentId = assignmentId,
            Active = true,
            Status = status.ToString(),
            Latitude = entry.Latitude,
            Longitude = entry.Longitude,
            AccuracyMeters = entry.AccuracyMeters,
            HeadingDegrees = entry.HeadingDegrees,
            UpdatedAt = entry.UpdatedAt,
            AgeSeconds = (int)Math.Max(0, age.TotalSeconds),
            IsStale = age > StaleAfter,
            RemainingMeters = entry.RemainingMeters,
            RemainingSeconds = entry.RemainingSeconds,
            // Arrival time comes from the navigation session's remaining time at the moment of the reading.
            EstimatedArrivalUtc = entry.RemainingSeconds is { } seconds ? entry.UpdatedAt.AddSeconds(seconds) : null,
            RoutePolyline = entry.RoutePolyline,
            RouteDistanceMeters = entry.RouteDistanceMeters,
            RouteDurationSeconds = entry.RouteDurationSeconds
        };
    }

    private static void Validate(HelpTrackingRequestDto r)
    {
        var errors = new Dictionary<string, string>();
        if (r.Latitude is not { } lat || !double.IsFinite(lat) || lat is < -90 or > 90) errors["Latitude"] = "INVALID";
        if (r.Longitude is not { } lng || !double.IsFinite(lng) || lng is < -180 or > 180) errors["Longitude"] = "INVALID";
        if (r.Latitude == 0 && r.Longitude == 0) errors["Latitude"] = "INVALID";
        if (r.AccuracyMeters is { } a && (!double.IsFinite(a) || a < 0 || a > 100000)) errors["AccuracyMeters"] = "INVALID";
        if (r.HeadingDegrees is { } h && (!double.IsFinite(h) || h < 0 || h > 360)) errors["HeadingDegrees"] = "INVALID";
        if (r.RemainingMeters is < 0 or > 5_000_000) errors["RemainingMeters"] = "INVALID";
        if (r.RemainingSeconds is < 0 or > 604_800) errors["RemainingSeconds"] = "INVALID";
        if (r.RoutePolyline is { Length: > 20000 }) errors["RoutePolyline"] = "TOO_LARGE";
        if (errors.Count > 0) throw new HelpMeOperationException("VALIDATION_FAILED", errors);
    }
}


