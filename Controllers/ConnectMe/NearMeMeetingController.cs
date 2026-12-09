using System.Net.Http.Json;
using System.Text.Json;
using Solo_Mate_backend.Services.TripPlanning.GoogleMaps;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.Repositories.ConnectMe;
using Solo_Mate_backend.Services.Authentication;

namespace Solo_Mate_backend.Controllers.ConnectMe;

[NonController, ApiController, ConnectMeApi]
[Authorize(Roles = AuthConstants.Roles.Traveler)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/v1/connect-me/meetings")]
public sealed class NearMeMeetingController(AppDbContext db,
    ConnectMeDiscoveryProjectionRepository discovery, NearMeLiveStore live,
    NearMeMeetingStore meetings) : ControllerBase
{
    public sealed record CreateRequest(Guid TravelerId);
    public sealed record AcceptRequest(bool ShareMeetingPoint, bool AllowExternalDirections,
        double Latitude, double Longitude, double AccuracyMeters, DateTimeOffset CapturedAtUtc, bool AllowInAppRouting = false, bool AllowNativeNavigation = false);
    private Guid Actor => ConnectMeApiAttribute.GetActor(User);
    private async Task<bool> Allowed(Guid actor, Guid other, CancellationToken ct) =>
        await discovery.QueryDiscoverableTravelers(actor).AnyAsync(x => x.UserId == other, ct) &&
        await db.DiscoveryPreferences.AsNoTracking().CountAsync(x =>
            (x.UserId == actor || x.UserId == other) && x.DiscoveryEnabled && x.NearMeEnabled, ct) == 2;

    [HttpPost]
    public async Task<IActionResult> Create(CreateRequest request, CancellationToken ct)
    {
        var actor = Actor;
        await discovery.EnsureEligibleActorAsync(actor, ct);
        if (actor == request.TravelerId || !await Allowed(actor, request.TravelerId, ct)) return Forbid();
        var fixes = live.Snapshot();
        var own = fixes.FirstOrDefault(x => x.UserId == actor);
        var peer = fixes.FirstOrDefault(x => x.UserId == request.TravelerId);
        if (own == null || peer == null || Distance(own, peer) > 25 || !live.IsCurrent(own) || !live.IsCurrent(peer))
            return Conflict(new { message = "Both travelers must be sharing nearby locations. Refresh and retry." });
        var created = meetings.Create(actor, request.TravelerId);
        return created == null ? Conflict(new { message = "A request is already active or the request limit has been reached." }) : Ok(new { created.Id });
    }

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct)
    {
        var actor = Actor;
        await discovery.EnsureEligibleActorAsync(actor, ct);
        var result = new List<object>();
        foreach (var entry in meetings.For(actor))
        {
            var other = entry.SenderId == actor ? entry.RecipientId : entry.SenderId;
            if (!await Allowed(actor, other, ct)) { meetings.Revoke(entry.Id); continue; }
            var name = await discovery.QueryDiscoverableTravelers(actor).Where(x => x.UserId == other)
                .Select(x => x.DisplayName).SingleOrDefaultAsync(ct);
            var m = meetings.Get(entry.Id, actor);
            if (m == null || name == null) continue;
            // Never include coordinates in pending, declined or cancelled responses.
            result.Add(new { m.Id, m.SenderId, m.RecipientId, otherName = name, m.Status, m.ExpiresAtUtc,
                m.SenderArrived, m.RecipientArrived,
                meetingPoint = m.Status == "Accepted" ? m.Point : null });
        }
        return Ok(result);
    }

    [HttpPost("{id:guid}/accept")]
    public async Task<IActionResult> Accept(Guid id, AcceptRequest request, CancellationToken ct)
    {
        var actor = Actor;
        await discovery.EnsureEligibleActorAsync(actor, ct);
        var m = meetings.Get(id, actor);
        if (m == null || m.Status != "Pending" || m.RecipientId != actor) return NotFound();
        if (!await Allowed(actor, m.SenderId, ct)) { meetings.Revoke(id); return Forbid(); }
        var now = DateTimeOffset.UtcNow;
        if (!request.ShareMeetingPoint || !double.IsFinite(request.Latitude) || request.Latitude is < -90 or > 90 ||
            !double.IsFinite(request.Longitude) || request.Longitude is < -180 or > 180 ||
            !double.IsFinite(request.AccuracyMeters) || request.AccuracyMeters is < 0 or > 250 ||
            request.CapturedAtUtc < now.AddSeconds(-60) || request.CapturedAtUtc > now.AddSeconds(15))
            return BadRequest(new { message = "A fresh location fix with accuracy within 250 m and explicit consent is required." });
        var point = new NearMeMeetingStore.MeetingPoint(request.Latitude, request.Longitude,
            request.AccuracyMeters, request.CapturedAtUtc.ToUniversalTime(), request.AllowExternalDirections, request.AllowInAppRouting, request.AllowInAppRouting && request.AllowNativeNavigation);
        return meetings.Accept(id, actor, point) ? NoContent() : Conflict();
    }

    public sealed record RouteRequest(double? Latitude, double? Longitude, double? AccuracyMeters,
        DateTimeOffset? CapturedAtUtc, string? TravelMode, bool ShareOriginWithGoogle);

    // A separate, explicitly opted-in route endpoint. Never weaken the public-only Trip Planning adapter.
    [HttpPost("{id:guid}/route")]
    public async Task<IActionResult> RouteToMeeting(Guid id, RouteRequest input, CancellationToken ct)
    {
        var actor = Actor;
        await discovery.EnsureEligibleActorAsync(actor, ct);
        var meeting = meetings.Get(id, actor);
        if (meeting is not { Status: "Accepted", Point: not null } || meeting.SenderId != actor)
            return NotFound();
        if (!await Allowed(actor, meeting.RecipientId, ct)) { meetings.Revoke(id); return Forbid(); }
        if (!meeting.Point.AllowInAppRouting || !input.ShareOriginWithGoogle) return Forbid();
        var config = HttpContext.RequestServices.GetRequiredService<IConfiguration>();
        if (!config.GetValue<bool>("ConnectMe:MeetingRoutes:Enabled") || !config.GetValue<bool>("GoogleMaps:Routes:Enabled"))
            return StatusCode(503, new { message = "Meeting route integration is disabled." });
        var options = HttpContext.RequestServices.GetService<GoogleMapsOptions>();
        var factory = HttpContext.RequestServices.GetService<IHttpClientFactory>();
        if (options is null || factory is null) return StatusCode(503, new { message = "Google Routes is not configured." });
        var now = DateTimeOffset.UtcNow;
        var mode = input.TravelMode;
        if (input.Latitude is not double lat || !double.IsFinite(lat) || lat is < -90 or > 90 ||
            input.Longitude is not double lng || !double.IsFinite(lng) || lng is < -180 or > 180 ||
            input.AccuracyMeters is not double accuracy || !double.IsFinite(accuracy) || accuracy is < 0 or > 250 ||
            input.CapturedAtUtc is not DateTimeOffset captured || captured < now.AddSeconds(-60) || captured > now.AddSeconds(15) ||
            mode is not ("WALK" or "DRIVE" or "BICYCLE"))
            return BadRequest(new { message = "A recent GPS fix within 250 m accuracy and a supported travel mode are required." });
        var point = meeting.Point;
        // The destination comes exclusively from the accepted meeting, never the client.
        if (!meetings.TryReserveRoute(id, actor)) return StatusCode(429, new { message = "Wait 20 seconds before requesting another route." });
        static object Waypoint(double latitude, double longitude) =>
            new { location = new { latLng = new { latitude, longitude } } };
        var body = new Dictionary<string, object> {
            ["origin"] = Waypoint(lat, lng), ["destination"] = Waypoint(point.Latitude, point.Longitude),
            ["travelMode"] = mode, ["computeAlternativeRoutes"] = false, ["polylineQuality"] = "HIGH_QUALITY",
            ["languageCode"] = options.LanguageCode, ["units"] = "METRIC"
        };
        if (mode == "DRIVE") body["routingPreference"] = "TRAFFIC_UNAWARE";
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(options.Timeout);
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Post, GoogleMapsOptions.RoutesEndpoint) { Content = JsonContent.Create(body) };
            req.Headers.Add("X-Goog-Api-Key", options.ApiKey);
            req.Headers.Add("X-Goog-FieldMask", "routes.distanceMeters,routes.duration,routes.polyline.encodedPolyline,routes.legs.steps.distanceMeters,routes.legs.steps.staticDuration,routes.legs.steps.polyline.encodedPolyline,routes.legs.steps.navigationInstruction.instructions,routes.legs.steps.navigationInstruction.maneuver");
            using var response = await factory.CreateClient(GoogleMapsOptions.HttpClientName).SendAsync(req, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            if (!response.IsSuccessStatusCode) return StatusCode(502, new { message = GoogleMapsErrors.Describe((int)response.StatusCode, "Routing") });
            await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: timeout.Token);
            if (!doc.RootElement.TryGetProperty("routes", out var routes) || routes.ValueKind != JsonValueKind.Array || routes.GetArrayLength() == 0)
                return NotFound(new { message = "No road route is available for this mode." });
            // Recheck permission after the provider call; never return cancelled/expired routes.
            if (!await Allowed(actor, meeting.RecipientId, ct)) { meetings.Revoke(id); return Forbid(); }
            var current = meetings.Get(id, actor);
            if (current is not { Status: "Accepted", Point: not null } || current.Point != point || !current.Point.AllowInAppRouting)
                return NotFound();
            return Ok(new { route = routes[0].Clone(), source = "Google Routes", expiresAtUtc = current.ExpiresAtUtc });
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { return StatusCode(504, new { message = "Route request timed out." }); }
        catch (Exception ex) when (ex is HttpRequestException or IOException or JsonException) { return StatusCode(502, new { message = "Routing provider unavailable." }); }
    }

    [HttpPost("{id:guid}/state/{operation}")]
    public async Task<IActionResult> Change(Guid id, string operation, CancellationToken ct)
    {
        var actor = Actor;
        await discovery.EnsureEligibleActorAsync(actor, ct);
        var m = meetings.Get(id, actor);
        if (m == null) return NotFound();
        if (operation != "cancel" && !await Allowed(actor, m.SenderId == actor ? m.RecipientId : m.SenderId, ct))
        { meetings.Revoke(id); return Forbid(); }
        return meetings.Change(id, actor, operation) ? NoContent() : Conflict();
    }

    private static double Distance(NearMeLiveStore.Fix a, NearMeLiveStore.Fix b)
    {
        const double r = Math.PI / 180;
        var h = Math.Pow(Math.Sin((b.Latitude-a.Latitude)*r/2),2) + Math.Cos(a.Latitude*r)*Math.Cos(b.Latitude*r)*Math.Pow(Math.Sin((b.Longitude-a.Longitude)*r/2),2);
        return 6371 * 2 * Math.Asin(Math.Sqrt(Math.Clamp(h,0,1)));
    }
}

// Temporary, single-host development state. Explicitly shared fixed point only;
// no movement history. Cancellation clears the point, and expiry removes the record.
public sealed class NearMeMeetingStore : IDisposable
{
    public sealed record MeetingPoint(double Latitude, double Longitude, double AccuracyMeters,
        DateTimeOffset CapturedAtUtc, bool AllowExternalDirections, bool AllowInAppRouting = false, bool AllowNativeNavigation = false);
    public sealed record Meeting(Guid Id, Guid SenderId, Guid RecipientId, string Status,
        DateTimeOffset ExpiresAtUtc, MeetingPoint? Point = null, bool SenderArrived = false, bool RecipientArrived = false);
    private readonly object gate = new();
    private readonly Dictionary<Guid, Meeting> items = new();
    private readonly Dictionary<Guid, DateTimeOffset> lastRoute = new();
    private readonly Timer timer;
    public NearMeMeetingStore() => timer = new Timer(_ => { lock(gate) Sweep(); }, null, TimeSpan.FromSeconds(15), TimeSpan.FromSeconds(15));
    private void Sweep() {
        var now = DateTimeOffset.UtcNow;
        foreach(var id in items.Where(x => x.Value.ExpiresAtUtc <= now).Select(x => x.Key).ToArray()) items.Remove(id);
        foreach(var id in lastRoute.Where(x => x.Value <= now.AddSeconds(-20)).Select(x => x.Key).ToArray()) lastRoute.Remove(id);
    }
    private static bool Participant(Meeting m, Guid actor) => m.SenderId == actor || m.RecipientId == actor;
    private static bool Active(Meeting m) => m.Status is "Pending" or "Accepted";
    public Meeting? Create(Guid actor, Guid other) { lock(gate) {
        Sweep();
        if(items.Count >= 5000 || items.Values.Count(m => m.SenderId == actor) >= 8 || items.Values.Count(m => Participant(m,other) && Active(m)) >= 8 || items.Values.Any(m => Active(m) && Participant(m,actor) && Participant(m,other))) return null;
        var m = new Meeting(Guid.NewGuid(), actor, other, "Pending", DateTimeOffset.UtcNow.AddMinutes(5)); items.Add(m.Id,m); return m;
    }}
    public Meeting[] For(Guid actor) { lock(gate) { Sweep(); return items.Values.Where(m => Participant(m,actor)).OrderByDescending(m => m.ExpiresAtUtc).ToArray(); }}
    public Meeting? Get(Guid id, Guid actor) { lock(gate) { Sweep(); return items.TryGetValue(id,out var m) && Participant(m,actor) ? m : null; }}
    public bool TryReserveRoute(Guid id, Guid actor) { lock(gate) {
        Sweep();
        if (!items.TryGetValue(id, out var m) || m.SenderId != actor || m.Status != "Accepted" || m.Point?.AllowInAppRouting != true || lastRoute.ContainsKey(actor)) return false;
        lastRoute[actor] = DateTimeOffset.UtcNow; return true;
    }}
    public void Revoke(Guid id) { lock(gate) items.Remove(id); }
    public bool Accept(Guid id, Guid actor, MeetingPoint point) { lock(gate) {
        Sweep(); if(!items.TryGetValue(id,out var m) || m.RecipientId != actor || m.Status != "Pending") return false;
        items[id] = m with { Status="Accepted", Point=point, ExpiresAtUtc=DateTimeOffset.UtcNow.AddMinutes(15) }; return true;
    }}
    public bool Change(Guid id, Guid actor, string action) { lock(gate) {
        Sweep(); if(!items.TryGetValue(id,out var m) || !Participant(m,actor)) return false;
        Meeting? next = action switch {
            "decline" when m.Status == "Pending" && m.RecipientId == actor => m with { Status="Declined", Point=null },
            "cancel" when Active(m) => m with { Status="Cancelled", Point=null },
            "arrive" when m.Status == "Accepted" && m.SenderId == actor => m with { SenderArrived=true },
            "arrive" when m.Status == "Accepted" && m.RecipientId == actor => m with { RecipientArrived=true },
            _ => null };
        if(next == null) return false; items[id]=next; return true;
    }}
    public void Dispose() { timer.Dispose(); lock(gate) { items.Clear(); lastRoute.Clear(); } }
}
