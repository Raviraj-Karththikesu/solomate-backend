using System.Net.Http.Headers;
using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Models;

namespace SoloMate.LiveCheck;

/// <summary>Shared state for one live host.</summary>
internal sealed class Ctx(LiveApi api, Seeder seed, LiveProfile profile)
{
    public LiveApi Api { get; } = api;
    public Seeder Seed { get; } = seed;
    public LiveProfile Profile { get; } = profile;
    private int _key;
    public string Key(string label) => $"lc-{Seed.Run}-{label}-{++_key}";
    public TripCatalogue? Catalogue { get; set; }
    public Account? NotificationRecipient { get; set; }

    /// <summary>The per-run signing material, held only in memory, used to forge negative-test tokens.</summary>
    public (string Issuer, string Audience, byte[] Key) Jwt { get; set; }

    /// <summary>Real token issuance through POST /api/auth/login.</summary>
    public async Task<Account> LoginAsync(Account account)
    {
        var r = await Api.Call($"login {account.Label}", "POST", "/api/auth/login", null,
            new { email = account.Email, password = account.Password }, 200);
        if (r.Status != 200) throw new InvalidOperationException($"Login failed for {account.Label} ({r.Status}).");
        account.AccessToken = r.Str("accessToken");
        account.RefreshToken = r.Str("refreshToken");
        Api.Assert(r.Str("role") == Expected(account.Role) && r.Str("tokenType") == "Bearer",
            $"login {account.Label} issues a {Expected(account.Role)} bearer token");
        return account;
    }

    public async Task<Account> UserAsync(string label, UserRole role = UserRole.Traveler, bool helping = false,
        bool profile = false, bool discovery = false, bool preferences = true) =>
        await LoginAsync(await Seed.UserAsync(label, role, helping, profile, discovery, preferences));

    private static string Expected(UserRole role) => role switch
    {
        UserRole.Traveler => "TRAVELER",
        UserRole.SystemAdministrator => "SYSTEM_ADMINISTRATOR",
        _ => "SERVICE_PROVIDER"
    };
}

internal static class Scenarios
{
    private const string Initial = "AAAAAAAAAAA=";
    private static readonly double Lat = 6.9271, Lon = 79.8612;

    // ------------------------------------------------------------------ Health
    public static async Task HealthAsync(Ctx c)
    {
        await c.Api.Call("health", "GET", "/api/health", null, null, 200);
        await c.Api.Call("liveness", "GET", "/api/health/live", null, null, 200);
        var ready = await c.Api.Call("readiness (DB + no pending migrations)", "GET", "/api/health/ready", null, null, 200);
        c.Api.Assert(!ready.Body.Contains("Server=", StringComparison.OrdinalIgnoreCase), "readiness exposes no connection details");
    }

    // ------------------------------------------------------------------ Authentication
    public static async Task AuthenticationAsync(Ctx c)
    {
        var a = c.Api;
        var user = await c.Seed.UserAsync("auth");
        await a.Call("login wrong password", "POST", "/api/auth/login", null,
            new { email = user.Email, password = "Wrong-password-" + c.Seed.Run }, 401);
        await c.LoginAsync(user);

        var refreshed = await a.Call("refresh rotates tokens", "POST", "/api/auth/refresh", null,
            new { refreshToken = user.RefreshToken }, 200);
        var oldRefresh = user.RefreshToken;
        user.AccessToken = refreshed.Str("accessToken");
        user.RefreshToken = refreshed.Str("refreshToken");
        a.Assert(user.RefreshToken != oldRefresh, "refresh issued a new refresh token");

        var newPassword = "Changed-" + c.Seed.Run + "-Pw1!";
        await a.Call("change password anonymous", "POST", "/api/auth/change-password", null,
            new { currentPassword = user.Password, newPassword, confirmPassword = newPassword }, 401);
        await a.Call("change password wrong current", "POST", "/api/auth/change-password", user.AccessToken,
            new { currentPassword = "Wrong-password-" + c.Seed.Run, newPassword, confirmPassword = newPassword }, 400);
        // These hosts configure no compromised-password source (P-2), so a new password cannot be
        // verified and the change fails closed with 400; the session must stay valid afterwards.
        await a.Call("change password fails closed without a password-safety source", "POST", "/api/auth/change-password",
            user.AccessToken, new { currentPassword = user.Password, newPassword, confirmPassword = newPassword }, 400);
        await a.Call("change password rejects mismatched confirmation", "POST", "/api/auth/change-password",
            user.AccessToken, new { currentPassword = user.Password, newPassword, confirmPassword = newPassword + "x" }, 400);

        await a.Call("logout anonymous", "POST", "/api/auth/logout", null, new { refreshToken = user.RefreshToken }, 401);
        await a.Call("logout", "POST", "/api/auth/logout", user.AccessToken, new { refreshToken = user.RefreshToken }, 204, 200);
        await a.Call("refresh after logout rejected", "POST", "/api/auth/refresh", null, new { refreshToken = user.RefreshToken }, 401);

        // The OTP and recovery entry points run their real flows (P-14). These hosts configure no
        // email provider (B-2) and no compromised-password source (P-2), so registration is rejected
        // by the password policy without creating an account, and recovery commits its challenge but
        // returns 503 because the code cannot be delivered. Google sign-in stays fail-closed (B-5).
        var email = $"livecheck-{c.Seed.Run}-register@example.invalid";
        await a.Call("register (breach check unavailable)", "POST", "/api/auth/register", null, new
        {
            fullName = "LiveCheck Register", email, password = "Lc-Register-Pass-" + c.Seed.Run,
            confirmPassword = "Lc-Register-Pass-" + c.Seed.Run
        }, 400);
        a.Assert(!await c.Seed.QueryAsync(db => db.Users.AnyAsync(u => u.Email == email)),
            "register created no account while the breach check is unavailable");
        var unknownChallenge = Guid.NewGuid();
        await a.Call("resend-otp unknown challenge", "POST", "/api/auth/resend-otp", null, new { challengeId = unknownChallenge }, 400);
        // Same generic answer whether or not an unverified account exists; nothing is sent here.
        await a.Call("resend-verification unknown email", "POST", "/api/auth/resend-verification", null,
            new { email = $"livecheck-{c.Seed.Run}-nobody@example.invalid" }, 200);
        await a.Call("verify-email unknown challenge", "POST", "/api/auth/verify-email", null,
            new { challengeId = unknownChallenge, code = "000000" }, 400);
        await a.Call("verify-email malformed code", "POST", "/api/auth/verify-email", null,
            new { challengeId = unknownChallenge, code = "12" }, 400);

        var recoveryUser = await c.Seed.UserAsync("recovery");
        await a.Call("forgot-password (email unavailable)", "POST", "/api/auth/forgot-password", null,
            new { email = recoveryUser.Email }, 503);
        await a.Call("verify-recovery-otp unknown challenge", "POST", "/api/auth/verify-recovery-otp", null,
            new { challengeId = unknownChallenge, code = "000000" }, 400);
        await a.Call("reset-password invalid token", "POST", "/api/auth/reset-password", null, new
        {
            resetToken = "invalid-" + c.Seed.Run, newPassword = "Lc-New-Password-" + c.Seed.Run,
            confirmPassword = "Lc-New-Password-" + c.Seed.Run
        }, 401);
        await a.Call("google sign-in (fail-closed)", "POST", "/api/auth/google", null, new { idToken = "synthetic-id-token" }, 503);
    }

    // ------------------------------------------------------------------ HelpMe
    public static async Task HelpMeAsync(Ctx c)
    {
        var a = c.Api;
        var requester = await c.UserAsync("hm-requester");
        var helper = await c.UserAsync("hm-helper");                     // helping mode switched on through the API
        var second = await c.UserAsync("hm-second", helping: true);
        await c.Seed.HelperAsync(second.Id, "DIRECTIONS", Lat + 0.004, Lon);
        var provider = await c.UserAsync("hm-provider", UserRole.ServiceProvider);

        await a.Call("anonymous", "GET", "/api/v1/help-requests/mine", null, null, 401);
        await a.Call("wrong role", "GET", "/api/v1/help-requests/mine", provider.AccessToken, null, 403);
        var categories = await a.Call("categories", "GET", "/api/v1/help/categories", requester.AccessToken, null, 200);
        a.Assert(categories.Body.Contains("DIRECTIONS"), "categories served from configuration");
        await a.CallAt("emergency directory (no verified data)", "GET", "/api/v1/emergency-contacts", [ "country=LK" ],
            requester.AccessToken, null, 503);

        var mode = await a.Call("helping-mode read", "GET", "/api/v1/helpers/helping-mode", helper.AccessToken, null, 200);
        await a.Call("availability read", "GET", "/api/v1/helpers/availability", helper.AccessToken, null, 200);
        await a.Call("helping-mode on", "PUT", "/api/v1/helpers/helping-mode", helper.AccessToken,
            new { enabled = true, expectedVersion = mode.Str("version"), idempotencyKey = c.Key("mode") }, 200);
        await a.Call("skills replace", "PUT", "/api/v1/helpers/skills", helper.AccessToken,
            new { categoryCodes = new[] { "DIRECTIONS", "TRANSPORT" }, idempotencyKey = c.Key("skills") }, 200);
        var skills = await a.Call("skills read", "GET", "/api/v1/helpers/skills", helper.AccessToken, null, 200);
        a.Assert(skills.Body.Contains("TRANSPORT"), "skills persisted");
        await a.Call("availability on", "PUT", "/api/v1/helpers/availability", helper.AccessToken, new
        {
            isAvailable = true, latitude = Lat + 0.003, longitude = Lon, locationCapturedAt = DateTimeOffset.UtcNow.AddSeconds(-2),
            locationSharingConsent = true, expectedVersion = Initial, idempotencyKey = c.Key("availability")
        }, 200);

        async Task<Resp> Create(string label) => await a.Call(label, "POST", "/api/v1/help-requests", requester.AccessToken, new
        {
            categoryCode = "DIRECTIONS", urgency = "URGENT", details = "LiveCheck: need directions to the station.",
            locationLabel = "Synthetic area", latitude = Lat, longitude = Lon,
            locationCapturedAt = DateTimeOffset.UtcNow.AddSeconds(-2), locationSharingConsent = true, idempotencyKey = c.Key("create")
        }, 201);

        // Request 1: offers -> decline + accept -> progress -> complete -> feedback.
        var created = await Create("create request");
        var requestId = created.Id("requestId");
        await a.Call("my requests", "GET", "/api/v1/help-requests/mine", requester.AccessToken, null, 200);
        await a.CallAt("request detail", "GET", "/api/v1/help-requests/{requestId}", [requestId], requester.AccessToken, null, 200);
        await a.CallAt("request events", "GET", "/api/v1/help-requests/{requestId}/events", [requestId], requester.AccessToken, null, 200);
        var helpers = await a.CallAt("nearby helpers", "GET", "/api/v1/help-requests/{requestId}/helpers", [requestId], requester.AccessToken, null, 200);
        a.Assert(helpers.Root.ValueKind == System.Text.Json.JsonValueKind.Array && helpers.Root.GetArrayLength() >= 2,
            "both eligible helpers discovered");

        async Task<Resp?> OfferFor(Account who, Guid request)
        {
            var mine = await a.Call($"my offers ({who.Label})", "GET", "/api/v1/help-offers/mine", who.AccessToken, null, 200);
            foreach (var o in mine.Root.EnumerateArray())
                if (o.GetProperty("requestId").GetGuid() == request)
                    return await a.CallAt($"offer detail ({who.Label})", "GET", "/api/v1/help-offers/{offerId}",
                        [o.GetProperty("offerId").GetGuid()], who.AccessToken, null, 200);
            a.Assert(false, $"{who.Label} received an offer for the request");
            return null;
        }

        var declined = await OfferFor(second, requestId);
        if (declined is not null)
            await a.CallAt("decline offer", "POST", "/api/v1/help-offers/{offerId}/decline", [declined.Id("offerId")], second.AccessToken,
                new { expectedVersion = declined.Str("version"), idempotencyKey = c.Key("decline") }, 200);
        var offer = await OfferFor(helper, requestId);
        if (offer is not null)
            await a.CallAt("accept offer", "POST", "/api/v1/help-offers/{offerId}/accept", [offer.Id("offerId")], helper.AccessToken,
                new { expectedVersion = offer.Str("version"), idempotencyKey = c.Key("accept") }, 200);

        var detail = await a.CallAt("request detail (assigned)", "GET", "/api/v1/help-requests/{requestId}", [requestId], requester.AccessToken, null, 200);
        var assignmentId = detail.Id("assignment", "assignmentId");
        var mine = await a.Call("my assignments", "GET", "/api/v1/assignments/mine", helper.AccessToken, null, 200);
        a.Assert(mine.Body.Contains(assignmentId.ToString()), "helper finds the accepted assignment");
        var assignment = await a.CallAt("assignment detail", "GET", "/api/v1/assignments/{assignmentId}", [assignmentId], helper.AccessToken, null, 200);
        // Navigation destination: the assigned helper only, while assigned or on the way.
        var destination = await a.CallAt("destination (helper, assigned)", "GET", "/api/v1/assignments/{assignmentId}/destination", [assignmentId], helper.AccessToken, null, 200);
        a.Assert(Math.Abs(destination.Root.GetProperty("latitude").GetDouble() - Lat) < 1e-6 &&
                 Math.Abs(destination.Root.GetProperty("longitude").GetDouble() - Lon) < 1e-6,
            "helper gets the traveler's exact point to navigate to");
        await a.CallAt("destination by the requester refused", "GET", "/api/v1/assignments/{assignmentId}/destination", [assignmentId], requester.AccessToken, null, 404);
        await a.CallAt("destination by a stranger refused", "GET", "/api/v1/assignments/{assignmentId}/destination", [assignmentId], second.AccessToken, null, 404);
        var onTheWay = await a.CallAt("assignment ON_THE_WAY", "PATCH", "/api/v1/assignments/{assignmentId}/status", [assignmentId], helper.AccessToken,
            new { status = "ON_THE_WAY", expectedVersion = assignment.Str("version"), idempotencyKey = c.Key("otw") }, 200);
        // Live tracking: the helper publishes while on the way; the requester follows; nobody else can.
        var fix = new
        {
            latitude = Lat + 0.0015, longitude = Lon, accuracyMeters = 8.0, headingDegrees = 90.0,
            remainingMeters = 420, remainingSeconds = 150,
            routePolyline = "_p~iF~ps|U_ulLnnqC_mqNvxq`@", routeDistanceMeters = 520, routeDurationSeconds = 180
        };
        await a.CallAt("tracking publish", "PUT", "/api/v1/assignments/{assignmentId}/tracking", [assignmentId], helper.AccessToken, fix, 200);
        var followed = await a.CallAt("tracking read (requester)", "GET", "/api/v1/assignments/{assignmentId}/tracking", [assignmentId], requester.AccessToken, null, 200);
        a.Assert(followed.Body.Contains("\"active\":true") && followed.Body.Contains("estimatedArrivalUtc") && followed.Body.Contains("routePolyline"),
            "requester sees the helper position, route and ETA");
        await a.CallAt("tracking publish too soon", "PUT", "/api/v1/assignments/{assignmentId}/tracking", [assignmentId], helper.AccessToken, fix, 429);
        await a.CallAt("tracking publish by requester refused", "PUT", "/api/v1/assignments/{assignmentId}/tracking", [assignmentId], requester.AccessToken, fix, 404);
        await a.CallAt("tracking read by a stranger refused", "GET", "/api/v1/assignments/{assignmentId}/tracking", [assignmentId], second.AccessToken, null, 404);
        await a.CallAt("tracking publish with bad coordinates", "PUT", "/api/v1/assignments/{assignmentId}/tracking", [assignmentId], helper.AccessToken,
            new { latitude = 999.0, longitude = Lon }, 400);

        await a.CallAt("assignment ARRIVED", "PATCH", "/api/v1/assignments/{assignmentId}/status", [assignmentId], helper.AccessToken,
            new { status = "ARRIVED", expectedVersion = onTheWay.Str("version"), idempotencyKey = c.Key("arrived") }, 200);
        var stopped = await a.CallAt("tracking read after ARRIVED", "GET", "/api/v1/assignments/{assignmentId}/tracking", [assignmentId], requester.AccessToken, null, 200);
        a.Assert(stopped.Body.Contains("\"active\":false") &&
                 (!stopped.Root.TryGetProperty("latitude", out var stoppedLat) || stoppedLat.ValueKind == System.Text.Json.JsonValueKind.Null),
            "after ARRIVED sharing has stopped and no position is disclosed");
        await a.CallAt("tracking publish after ARRIVED rejected", "PUT", "/api/v1/assignments/{assignmentId}/tracking", [assignmentId], helper.AccessToken, fix, 409);
        await a.CallAt("destination after ARRIVED withheld", "GET", "/api/v1/assignments/{assignmentId}/destination", [assignmentId], helper.AccessToken, null, 409);
        detail = await a.CallAt("request detail (arrived)", "GET", "/api/v1/help-requests/{requestId}", [requestId], requester.AccessToken, null, 200);
        await a.CallAt("complete request", "POST", "/api/v1/help-requests/{requestId}/complete", [requestId], requester.AccessToken,
            new { expectedVersion = detail.Str("version"), idempotencyKey = c.Key("complete") }, 200);
        await a.CallAt("submit feedback", "POST", "/api/v1/help-requests/{requestId}/feedback", [requestId], requester.AccessToken,
            new { stars = 5, comment = "LiveCheck synthetic thanks.", idempotencyKey = c.Key("feedback") }, 201, 200);
        await a.CallAt("read feedback", "GET", "/api/v1/help-requests/{requestId}/feedback", [requestId], requester.AccessToken, null, 200);

        // Request 2: cancellation.
        await c.Seed.RefreshHelperAsync(second.Id);
        var toCancel = await Create("create request (to cancel)");
        await a.CallAt("cancel request", "POST", "/api/v1/help-requests/{requestId}/cancel", [toCancel.Id("requestId")], requester.AccessToken,
            new { reason = "LiveCheck no longer needed", expectedVersion = toCancel.Str("version"), idempotencyKey = c.Key("cancel") }, 200);

        // Request 3: helper withdrawal after assignment.
        await c.Seed.RefreshHelperAsync(helper.Id);
        var toWithdraw = await Create("create request (to withdraw)");
        var withdrawOffer = await OfferFor(helper, toWithdraw.Id("requestId"));
        if (withdrawOffer is not null)
        {
            await a.CallAt("accept offer (to withdraw)", "POST", "/api/v1/help-offers/{offerId}/accept", [withdrawOffer.Id("offerId")], helper.AccessToken,
                new { expectedVersion = withdrawOffer.Str("version"), idempotencyKey = c.Key("accept2") }, 200);
            var d3 = await a.CallAt("request detail (withdraw)", "GET", "/api/v1/help-requests/{requestId}", [toWithdraw.Id("requestId")], requester.AccessToken, null, 200);
            await a.CallAt("helper withdraws", "POST", "/api/v1/assignments/{assignmentId}/withdraw", [d3.Id("assignment", "assignmentId")], helper.AccessToken,
                new { reason = "LiveCheck helper unavailable", expectedVersion = d3.Str("assignment", "version"), idempotencyKey = c.Key("withdraw") }, 204);
            var after = await a.CallAt("request detail (after withdraw)", "GET", "/api/v1/help-requests/{requestId}", [toWithdraw.Id("requestId")], requester.AccessToken, null, 200);
            a.Assert(after.Str("status") is "1" or "2", "helper withdrawal returns the request to searching");
            await a.CallAt("requester can still cancel after helper withdrawal", "POST", "/api/v1/help-requests/{requestId}/cancel", [toWithdraw.Id("requestId")], requester.AccessToken,
                new { reason = "LiveCheck repeat", expectedVersion = after.Str("version"), idempotencyKey = c.Key("cancel2") }, 200);
        }
        var outbox = await c.Seed.QueryAsync(db => db.OutboxEvents.CountAsync(e => e.AggregateId == requestId));
        a.Assert(outbox > 0, "HelpMe producer staged outbox events for the request");
        c.NotificationRecipient = helper;
    }

    // ------------------------------------------------------------------ Notifications
    public static async Task NotificationsAsync(Ctx c, Account recipient, Account wrongRole)
    {
        var a = c.Api;
        await a.Call("anonymous", "GET", "/api/v1/me/notifications", null, null, 401);
        await a.Call("wrong role", "GET", "/api/v1/me/notifications", wrongRole.AccessToken, null, 403);

        // The outbox worker (1 s poll) turns staged module events into inbox rows.
        Resp? page = null;
        for (var i = 0; i < 40; i++)
        {
            page = await a.CallAt("inbox", "GET", "/api/v1/me/notifications", ["filter=all&limit=20"], recipient.AccessToken, null, 200);
            if (page.Get("items").ValueKind == System.Text.Json.JsonValueKind.Array && page.Get("items").GetArrayLength() > 0) break;
            await Task.Delay(500);
        }
        var items = page!.Get("items");
        a.Assert(items.ValueKind == System.Text.Json.JsonValueKind.Array && items.GetArrayLength() > 0,
            "outbox worker delivered module events to the in-app inbox");
        if (items.ValueKind == System.Text.Json.JsonValueKind.Array && items.GetArrayLength() > 0)
        {
            var id = items[0].GetProperty("id").GetGuid();
            await a.CallAt("resolve target", "GET", "/api/v1/me/notifications/{notificationId}/target", [id], recipient.AccessToken, null, 200);
            await a.CallAt("mark read", "PATCH", "/api/v1/me/notifications/{notificationId}/read", [id], recipient.AccessToken, null, 204, 200);
            page = await a.CallAt("inbox (unread)", "GET", "/api/v1/me/notifications", ["filter=unread&limit=20"], recipient.AccessToken, null, 200);
        }
        await a.Call("read all", "POST", "/api/v1/me/notifications/read-all", recipient.AccessToken,
            new { readAllBoundary = page.Str("readAllBoundary") }, 204, 200);
        var prefs = await a.Call("preferences read", "GET", "/api/v1/me/notification-preferences", recipient.AccessToken, null, 200);
        await a.Call("preferences update", "PUT", "/api/v1/me/notification-preferences", recipient.AccessToken, new
        {
            pushEnabled = true, connectMePush = true, chatPush = false, helpMePush = true, version = int.Parse(prefs.Str("version"))
        }, 200);
        var install = "lc-install-" + c.Seed.Run;
        await a.CallAt("device register", "PUT", "/api/v1/me/devices/{installationId}", [install], recipient.AccessToken,
            new { token = "synthetic-device-token-" + c.Seed.Run, platform = "android" }, 200);
        await a.CallAt("device deactivate", "DELETE", "/api/v1/me/devices/{installationId}", [install], recipient.AccessToken, null, 204);
    }

    // ------------------------------------------------------------------ Trip Planning
    public static async Task TripPlanningAsync(Ctx c)
    {
        var a = c.Api;
        var cat = c.Catalogue ??= await c.Seed.TripCatalogueAsync();
        var traveler = await c.UserAsync("trip-traveler");
        var admin = await c.UserAsync("trip-admin", UserRole.SystemAdministrator);
        var t = traveler.AccessToken;

        await a.Call("anonymous", "GET", "/api/v1/trips", null, null, 401);
        await a.Call("wrong role", "GET", "/api/v1/trips", admin.AccessToken, null, 403);
        var search = $"districtId={cat.DistrictId}&radiusKm=25&startLat={Lat}&startLng={Lon}&page=1&pageSize=20";
        var attractions = await a.CallAt("attraction search", "GET", "/api/v1/attractions", [search], t, null, 200);
        a.Assert(attractions.Body.Contains(cat.Attractions[0].ToString()), "seeded attractions returned");
        await a.CallAt("attraction detail", "GET", "/api/v1/attractions/{attractionId}", [cat.Attractions[0]], t, null, 200);
        var districts = await a.Call("district catalogue", "GET", "/api/v1/districts", t, null, 200);
        a.Assert(districts.Body.Contains(cat.DistrictId.ToString()), "seeded district listed");
        await a.Call("interest catalogue", "GET", "/api/v1/interests", t, null, 200);
        await a.Call("district catalogue wrong role", "GET", "/api/v1/districts", admin.AccessToken, null, 403);

        var today = DateOnly.FromDateTime(DateTime.UtcNow.Date);
        object Loc(double lat, double lon) => new { source = "manual", latitude = lat, longitude = lon, gpsConsentGranted = false };
        await a.Call("route estimate (routing unavailable)", "POST", "/api/v1/trips/route-estimates", t, new
        {
            districtId = cat.DistrictId, origin = Loc(6.9271, 79.8612), destination = Loc(6.9344, 79.8428),
            startDate = today.AddDays(2), endDate = today.AddDays(2), travelMode = "DRIVE",
            stops = new[] { new { attractionId = cat.Attractions[0], visitMinutes = 30 } }
        }, 503);
        object Write(byte[]? rowVersion = null) => new
        {
            title = "LiveCheck trip " + c.Seed.Run, districtId = cat.DistrictId, startPoint = Loc(6.9271, 79.8612),
            destination = Loc(6.9344, 79.8428), startDate = today.AddDays(2), endDate = today.AddDays(2), travelMode = "DRIVE",
            stops = new[] { new { attractionId = cat.Attractions[0], dayNumber = 1, sortOrder = 1, visitMinutes = 30 } },
            interestIds = new[] { cat.Interests[0] }, rowVersion
        };
        await a.Call("create trip (routing unavailable)", "POST", "/api/v1/trips", t, Write(), 503);

        var editable = await c.Seed.TripAsync(traveler.Id, cat, 3);
        var toStart = await c.Seed.TripAsync(traveler.Id, cat, 0);
        var toCancel = await c.Seed.TripAsync(traveler.Id, cat, 5);
        await a.CallAt("list trips", "GET", "/api/v1/trips", ["page=1&pageSize=20"], t, null, 200);
        var details = await a.CallAt("trip detail", "GET", "/api/v1/trips/{tripId}", [editable], t, null, 200);
        var version = Convert.FromBase64String(details.Str("rowVersion"));
        await a.CallAt("update trip (routing unavailable)", "PUT", "/api/v1/trips/{tripId}", [editable], t, Write(version), 503);
        var stops = await c.Seed.QueryAsync(db => db.TripStops.Where(s => s.TripId == editable).OrderBy(s => s.SortOrder)
            .Select(s => s.TripStopId).ToListAsync());
        await a.CallAt("add stop (routing unavailable)", "POST", "/api/v1/trips/{tripId}/stops", [editable], t,
            new { rowVersion = version, attractionId = cat.Attractions[2], dayNumber = 1, position = 3, visitMinutes = 20 }, 503);
        await a.CallAt("reorder stops (routing unavailable)", "PUT", "/api/v1/trips/{tripId}/stops/reorder", [editable], t,
            new { rowVersion = version, dayNumber = 1, orderedTripStopIds = new[] { stops[1], stops[0] } }, 503);
        await a.CallAt("remove stop (routing unavailable)", "DELETE", "/api/v1/trips/{tripId}/stops/{stopId}", [editable, stops[1]], t,
            new { rowVersion = version }, 503);
        await a.CallAt("delete trip (no deletable statuses approved)", "DELETE", "/api/v1/trips/{tripId}", [editable], t,
            new { rowVersion = version }, 409);

        var startDetails = await a.CallAt("trip detail (start)", "GET", "/api/v1/trips/{tripId}", [toStart], t, null, 200);
        var started = await a.CallAt("start trip", "POST", "/api/v1/trips/{tripId}/start", [toStart], t,
            new { rowVersion = Convert.FromBase64String(startDetails.Str("rowVersion")) }, 200);
        var afterStart = await a.CallAt("trip detail (started)", "GET", "/api/v1/trips/{tripId}", [toStart], t, null, 200);
        await a.CallAt("complete trip", "POST", "/api/v1/trips/{tripId}/complete", [toStart], t,
            new { rowVersion = Convert.FromBase64String(afterStart.Str("rowVersion")) }, 200);
        var cancelDetails = await a.CallAt("trip detail (cancel)", "GET", "/api/v1/trips/{tripId}", [toCancel], t, null, 200);
        // Cancellation is not approved yet (TripLifecycleService: Cancel => false).
        await a.CallAt("cancel trip (not approved)", "POST", "/api/v1/trips/{tripId}/cancel", [toCancel], t,
            new { rowVersion = Convert.FromBase64String(cancelDetails.Str("rowVersion")) }, 409);
        _ = started;
    }

    // ------------------------------------------------------------------ Administration
    public static async Task AdministrationAsync(Ctx c, string approvedSlug, string origin)
    {
        var a = c.Api;
        var admin = await c.UserAsync("admin", UserRole.SystemAdministrator);
        var reporter = await c.UserAsync("admin-reporter");
        var target = await c.Seed.UserAsync("admin-target");
        var owner = await c.Seed.UserAsync("admin-provider-owner", UserRole.ServiceProvider);
        var providerId = await c.Seed.ProviderProfileAsync(owner.Id, "PendingReview", "admin review");
        var reportId = await c.Seed.ReportAsync(reporter.Id, target.Id, origin);
        var t = admin.AccessToken;

        await a.Call("anonymous", "GET", "/api/v1/admin/users", null, null, 401);
        await a.Call("wrong role", "GET", "/api/v1/admin/users", reporter.AccessToken, null, 403);
        await a.CallAt("users list", "GET", "/api/v1/admin/users", ["sort=newest&page=1&pageSize=20"], t, null, 200);
        var user = await a.CallAt("user detail", "GET", "/api/v1/admin/users/{userId}", [target.Id], t, null, 200);
        await a.CallAt("restrict user", "PATCH", "/api/v1/admin/users/{userId}/status", [target.Id], t,
            new { targetStatus = "Restricted", reason = "LiveCheck synthetic restriction", expectedVersion = user.Str("version") }, 200);
        await a.Call("dashboard summary", "GET", "/api/v1/admin/dashboard/summary", t, null, 200);

        await a.CallAt("categories list", "GET", "/api/v1/admin/service-categories", ["page=1&pageSize=20"], t, null, 200);
        var created = await a.Call("category create", "POST", "/api/v1/admin/service-categories", t,
            new { name = "LiveCheck Category " + c.Seed.Run, slug = approvedSlug }, 201);
        var categoryId = created.Id("categoryId");
        var got = await a.CallAt("category detail", "GET", "/api/v1/admin/service-categories/{id}", [categoryId], t, null, 200);
        var renamed = await a.CallAt("category rename", "PATCH", "/api/v1/admin/service-categories/{id}", [categoryId], t,
            new { name = "LiveCheck Category Renamed " + c.Seed.Run, expectedVersion = got.Str("version") }, 200);
        await a.CallAt("category activate", "PATCH", "/api/v1/admin/service-categories/{id}/status", [categoryId], t,
            new { isActive = true, expectedVersion = renamed.Str("version") }, 200);

        await a.CallAt("provider profiles", "GET", "/api/v1/admin/provider-profiles", ["sort=newest&page=1&pageSize=20"], t, null, 200);
        var provider = await a.CallAt("provider profile detail", "GET", "/api/v1/admin/provider-profiles/{id}", [providerId], t, null, 200);
        await a.CallAt("provider review", "POST", "/api/v1/admin/provider-profiles/{id}/review", [providerId], t,
            new { decision = "ChangesRequested", reason = "LiveCheck synthetic feedback", expectedVersion = provider.Str("version") }, 200);

        var lister = await c.Seed.UserAsync("admin-listing-owner", UserRole.ServiceProvider);
        var listerProfile = await c.Seed.ProviderProfileAsync(lister.Id, "Approved", "admin listing");
        var listingCategory = await c.Seed.ActiveCategoryAsync("livecheck-admin-listing-" + c.Seed.Run);
        var pendingListing = await c.Seed.ListingAsync(listerProfile, listingCategory, "pending listing", "PendingReview");
        var pendingVersion = await c.Seed.QueryAsync(db => db.Set<ProviderListing>().Where(l => l.ListingId == pendingListing)
            .Select(l => l.RowVersion).SingleAsync());
        await a.Call("listing queue anonymous", "GET", "/api/v1/admin/listings", null, null, 401);
        await a.Call("listing queue wrong role", "GET", "/api/v1/admin/listings", reporter.AccessToken, null, 403);
        await a.CallAt("listing queue", "GET", "/api/v1/admin/listings", ["status=PendingReview&page=1&pageSize=20"], t, null, 200);
        await a.CallAt("listing review needs a reason", "POST", "/api/v1/admin/listings/{id}/review", [pendingListing], t,
            new { decision = "Approved", reason = "", expectedVersion = Convert.ToBase64String(pendingVersion) }, 400);
        await a.CallAt("listing review approves and publishes", "POST", "/api/v1/admin/listings/{id}/review", [pendingListing], t,
            new { decision = "Approved", reason = "LiveCheck synthetic approval", expectedVersion = Convert.ToBase64String(pendingVersion) }, 200);
        await a.CallAt("listing review is not repeatable", "POST", "/api/v1/admin/listings/{id}/review", [pendingListing], t,
            new { decision = "Rejected", reason = "LiveCheck repeat", expectedVersion = Convert.ToBase64String(pendingVersion) }, 409);

        // Catalogue place management (the places Trip Planning and Local Lens share).
        var placeDistrict = await c.Seed.QueryAsync(db => db.Districts.Where(d => d.IsActive).Select(d => d.DistrictId).FirstAsync());
        var placeName = "LiveCheck Place " + c.Seed.Run;
        var place = await a.Call("place create", "POST", "/api/v1/admin/places", t,
            new { districtId = placeDistrict, name = placeName, description = "Synthetic place", latitude = 7.29, longitude = 80.63, defaultVisitMinutes = 30 }, 201);
        var placeId = place.Id("attractionId");
        await a.Call("place create duplicate name", "POST", "/api/v1/admin/places", t,
            new { districtId = placeDistrict, name = placeName, latitude = 7.29, longitude = 80.63 }, 409);
        await a.Call("place create bad coordinates", "POST", "/api/v1/admin/places", t,
            new { districtId = placeDistrict, name = placeName + " bad", latitude = 123, longitude = 80.6 }, 400);
        await a.Call("place create wrong role", "POST", "/api/v1/admin/places", reporter.AccessToken,
            new { districtId = placeDistrict, name = placeName + " role", latitude = 7, longitude = 80 }, 403);
        await a.Call("place districts", "GET", "/api/v1/admin/places/districts", t, null, 200);
        await a.CallAt("place detail", "GET", "/api/v1/admin/places/{id}", [placeId], t, null, 200);
        await a.CallAt("place list", "GET", "/api/v1/admin/places", ["search=" + Uri.EscapeDataString(placeName) + "&page=1&pageSize=20"], t, null, 200);
        await a.CallAt("place update", "PUT", "/api/v1/admin/places/{id}", [placeId], t,
            new { districtId = placeDistrict, name = placeName, description = "Edited", latitude = 7.2907, longitude = 80.6338, defaultVisitMinutes = 45 }, 200);
        await a.CallAt("place deactivate", "PATCH", "/api/v1/admin/places/{id}/status", [placeId], t, new { isActive = false }, 200);

        await a.CallAt("reports list", "GET", "/api/v1/admin/reports", ["sort=newest&page=1&pageSize=20"], t, null, 200);
        var report = await a.CallAt("report detail", "GET", "/api/v1/admin/reports/{reportId}", [reportId], t, null, 200);
        var review = await a.CallAt("report start review", "POST", "/api/v1/admin/reports/{reportId}/start-review", [reportId], t,
            new { expectedVersion = report.Str("version") }, 200);
        await a.CallAt("report decision", "POST", "/api/v1/admin/reports/{reportId}/decisions", [reportId], t,
            new { decision = "Resolved", reason = "LiveCheck synthetic resolution", expectedVersion = review.Str("version") }, 200);
        var audit = await a.Call("audit events", "GET", "/api/v1/admin/audit-events", t, null, 200);
        a.Assert(audit.Body.Contains(target.Id.ToString(), StringComparison.OrdinalIgnoreCase) ||
                 audit.Body.Contains(reportId.ToString(), StringComparison.OrdinalIgnoreCase), "audit history records the administrator actions");
    }

    // ------------------------------------------------------------------ Connect Me
    public static async Task<Account> ConnectMeAsync(Ctx c)
    {
        var a = c.Api;
        var actor = await c.UserAsync("cm-actor", profile: true, discovery: true);
        var buddy = await c.UserAsync("cm-buddy", profile: true, discovery: true);
        var third = await c.UserAsync("cm-third", profile: true, discovery: true);
        var fourth = await c.UserAsync("cm-fourth", profile: true, discovery: true);
        var fifth = await c.UserAsync("cm-fifth", profile: true, discovery: true);
        var provider = await c.UserAsync("cm-provider", UserRole.ServiceProvider);
        var t = actor.AccessToken;
        const string root = "/api/v1/connect-me";

        await a.Call("anonymous", "GET", root + "/travelers", null, null, 401);
        await a.Call("wrong role", "GET", root + "/travelers", provider.AccessToken, null, 403);
        await a.Call("discovery preferences read", "GET", root + "/discovery-preferences", t, null, 200);
        await a.Call("discovery preferences update", "PUT", root + "/discovery-preferences", t,
            new { discoveryEnabled = true, showOnlineStatus = false, nearMeEnabled = false }, 200);
        var found = await a.CallAt("discovery", "GET", root + "/travelers", [$"searchTerm=LiveCheck {c.Seed.Run}&limit=50"], t, null, 200);
        a.Assert(found.Body.Contains(buddy.Id.ToString(), StringComparison.OrdinalIgnoreCase), "discovery finds seeded travelers");
        await a.CallAt("traveler profile", "GET", root + "/travelers/{travelerId}", [buddy.Id], t, null, 200);

        async Task<Resp> Request(Account from, Account to, string label) =>
            await a.Call(label, "POST", root + "/requests", from.AccessToken, new { recipientId = to.Id }, 200);
        var toBuddy = await Request(actor, buddy, "request buddy");
        var toThird = await Request(actor, third, "request third");
        var toFourth = await Request(actor, fourth, "request fourth (to cancel)");
        var fromFifth = await Request(fifth, actor, "request from fifth (to decline)");
        await a.Call("requests list", "GET", root + "/requests", t, null, 200);
        var accepted = await a.CallAt("accept", "POST", root + "/requests/{requestId}/accept", [toBuddy.Id("requestId")], buddy.AccessToken,
            new { expectedVersion = toBuddy.Str("version") }, 200);
        var acceptedThird = await a.CallAt("accept (third)", "POST", root + "/requests/{requestId}/accept", [toThird.Id("requestId")], third.AccessToken,
            new { expectedVersion = toThird.Str("version") }, 200);
        await a.CallAt("cancel", "POST", root + "/requests/{requestId}/cancel", [toFourth.Id("requestId")], t,
            new { expectedVersion = toFourth.Str("version") }, 200);
        await a.CallAt("decline", "POST", root + "/requests/{requestId}/decline", [fromFifth.Id("requestId")], t,
            new { expectedVersion = fromFifth.Str("version") }, 200);
        var connection = accepted.Id("connectionId");
        var connectionThird = acceptedThird.Id("connectionId");
        await a.Call("connections", "GET", root + "/connections", t, null, 200);

        var sent = await a.Call("send message", "POST", root + "/chat/messages", t,
            new { connectionId = connection, clientMessageId = Guid.NewGuid(), kind = "Text", text = "LiveCheck hello" }, 200);
        var messageId = sent.Id("messageId");
        await a.CallAt("history", "GET", root + "/chat/connections/{connectionId}/messages", [connection], buddy.AccessToken, null, 200);
        await a.Call("delivered receipt", "POST", root + "/chat/receipts/delivered", buddy.AccessToken, new { messageId }, 204);
        await a.Call("read receipt", "POST", root + "/chat/receipts/read", buddy.AccessToken,
            new { connectionId = connection, throughSequence = long.Parse(sent.Str("sequence")) }, 204);
        await a.CallAt("edit message", "PUT", root + "/chat/messages/{messageId}", [messageId], t,
            new { content = "LiveCheck hello (edited)", expectedVersion = sent.Str("version") }, 200);
        await a.CallAt("forward message", "POST", root + "/chat/messages/{messageId}/forward", [messageId], t,
            new { targetConnectionId = connectionThird, clientMessageId = Guid.NewGuid() }, 200);
        await a.CallAt("delete for me", "POST", root + "/chat/messages/{messageId}/delete-for-me", [messageId], t,
            new { operationId = Guid.NewGuid() }, 200, 204);
        // Attachment uploads are not configured on this host, so a valid upload fails closed with 503;
        // a missing file is rejected first, and an unknown attachment reads as 404 (no existence leak).
        await a.Call("upload attachment without a file", "POST", root + "/chat/attachments", t,
            new MultipartFormDataContent { { new StringContent(connection.ToString()), "connectionId" }, { new StringContent("Image"), "kind" } }, 400);
        await a.Call("upload attachment (uploads not enabled)", "POST", root + "/chat/attachments", t,
            Multipart(("connectionId", connection.ToString()), ("kind", "Image")), 503);
        await a.CallAt("unknown attachment", "GET", root + "/chat/attachments/{attachmentId}", [Guid.NewGuid()], buddy.AccessToken, null, 404);
        await a.Call("inbox", "GET", root + "/chat/inbox", t, null, 200);
        await a.CallAt("change feed", "GET", root + "/chat/connections/{connectionId}/changes", [connection], t, null, 200);
        var pinned = await a.CallAt("pin conversation", "PATCH", root + "/chat/connections/{connectionId}/preferences", [connection], t,
            new { isPinned = true }, 200);
        var cleared = await a.CallAt("clear conversation", "POST", root + "/chat/connections/{connectionId}/clear", [connection], t,
            new { operationId = Guid.NewGuid(), expectedVersion = pinned.Str("version") }, 200);
        await a.CallAt("delete conversation", "POST", root + "/chat/connections/{connectionId}/delete", [connection], t,
            new { operationId = Guid.NewGuid(), expectedVersion = cleared.Str("preferenceVersion") }, 200);

        await a.Call("report traveler", "POST", root + "/reports", t,
            new { travelerId = buddy.Id, category = "Harassment", description = "LiveCheck synthetic report" }, 200);
        await a.Call("block", "POST", root + "/blocks", t, new { travelerId = fifth.Id }, 204);
        await a.Call("blocks list", "GET", root + "/blocks", t, null, 200);
        await a.CallAt("unblock", "DELETE", root + "/blocks/{travelerId}", [fifth.Id], t, null, 204);
        await a.CallAt("disconnect", "POST", root + "/connections/{connectionId}/disconnect", [connectionThird], t, null, 204);
        return buddy; // received a connection request -> notification recipient
    }

    // ------------------------------------------------------------------ Security negatives (Core host)
    public static async Task SecurityAsync(Ctx c)
    {
        var a = c.Api;
        var cat = c.Catalogue ??= await c.Seed.TripCatalogueAsync();
        var owner = await c.UserAsync("sec-owner");
        var other = await c.UserAsync("sec-other");
        var admin = await c.UserAsync("sec-admin", UserRole.SystemAdministrator);
        var trip = await c.Seed.TripAsync(owner.Id, cat, 6);
        const string trips = "/api/v1/trips";

        string Forge(Account who, string role, DateTimeOffset issued, TimeSpan lifetime, byte[]? key = null)
        {
            var real = new Microsoft.IdentityModel.JsonWebTokens.JsonWebToken(who.AccessToken);
            var signing = new Microsoft.IdentityModel.Tokens.SigningCredentials(
                new Microsoft.IdentityModel.Tokens.SymmetricSecurityKey(key ?? c.Jwt.Key),
                Microsoft.IdentityModel.Tokens.SecurityAlgorithms.HmacSha256);
            return new Microsoft.IdentityModel.JsonWebTokens.JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false }
                .CreateToken(new Microsoft.IdentityModel.Tokens.SecurityTokenDescriptor
                {
                    Issuer = c.Jwt.Issuer, Audience = c.Jwt.Audience, IssuedAt = issued.UtcDateTime,
                    NotBefore = issued.UtcDateTime, Expires = issued.Add(lifetime).UtcDateTime, SigningCredentials = signing,
                    Claims = new Dictionary<string, object>
                    {
                        ["sub"] = who.Id.ToString("D"), ["role"] = role, ["sid"] = real.GetClaim("sid").Value,
                        ["jti"] = Guid.NewGuid().ToString("D")
                    }
                });
        }

        var now = DateTimeOffset.UtcNow;
        await a.Call("forged token with the real key is accepted (control)", "GET", trips,
            Forge(owner, "TRAVELER", now.AddSeconds(-5), TimeSpan.FromMinutes(10)), null, 200);
        await a.Call("malformed bearer token", "GET", trips, "not-a-jwt", null, 401);
        await a.Call("token signed with another key", "GET", trips,
            Forge(owner, "TRAVELER", now.AddSeconds(-5), TimeSpan.FromMinutes(10), System.Security.Cryptography.RandomNumberGenerator.GetBytes(64)), null, 401);
        await a.Call("expired token", "GET", trips, Forge(owner, "TRAVELER", now.AddMinutes(-20), TimeSpan.FromMinutes(10)), null, 401);
        await a.Call("token lifetime above policy (24 h)", "GET", trips, Forge(owner, "TRAVELER", now.AddSeconds(-5), TimeSpan.FromHours(24)), null, 401);
        await a.Call("role claim escalated to administrator", "GET", "/api/v1/admin/users",
            Forge(owner, "SYSTEM_ADMINISTRATOR", now.AddSeconds(-5), TimeSpan.FromMinutes(10)), null, 401);

        // Revoked session: the unexpired access token of a logged-out session is refused everywhere.
        var leaving = await c.UserAsync("sec-logout");
        await a.Call("logout", "POST", "/api/auth/logout", leaving.AccessToken, new { refreshToken = leaving.RefreshToken }, 204);
        await a.Call("access token of revoked session (trips)", "GET", trips, leaving.AccessToken, null, 401);
        await a.Call("access token of revoked session (help)", "GET", "/api/v1/help-requests/mine", leaving.AccessToken, null, 401);

        // Deactivated account: existing token and new login are both refused.
        var inactive = await c.UserAsync("sec-inactive");
        await c.Seed.QueryAsync(async db =>
        {
            var u = await db.Users.SingleAsync(x => x.UserId == inactive.Id);
            u.IsActive = false;
            return await db.SaveChangesAsync();
        });
        await a.Call("token of deactivated account", "GET", trips, inactive.AccessToken, null, 401);
        await a.Call("login of deactivated account", "POST", "/api/auth/login", null,
            new { email = inactive.Email, password = inactive.Password }, 401);

        // Account restriction applied live by an administrator.
        var restricted = await c.UserAsync("sec-restricted");
        var detail = await a.CallAt("user detail", "GET", "/api/v1/admin/users/{userId}", [restricted.Id], admin.AccessToken, null, 200);
        await a.CallAt("restrict account", "PATCH", "/api/v1/admin/users/{userId}/status", [restricted.Id], admin.AccessToken,
            new { targetStatus = "Restricted", reason = "LiveCheck security restriction", expectedVersion = detail.Str("version") }, 200);
        var afterRestriction = await a.Call("restricted account calls HelpMe", "GET", "/api/v1/help-requests/mine", restricted.AccessToken, null, 401, 403);
        a.Assert(afterRestriction.Status is 401 or 403, $"restricted account refused ({afterRestriction.Status})");
        await a.Call("restricted account login", "POST", "/api/auth/login", null,
            new { email = restricted.Email, password = restricted.Password }, 401, 403);

        // Ownership: another traveler cannot read or mutate the owner's resources.
        await a.CallAt("other traveler reads trip", "GET", trips + "/{tripId}", [trip], other.AccessToken, null, 404);
        var tripDetail = await a.CallAt("owner reads trip", "GET", trips + "/{tripId}", [trip], owner.AccessToken, null, 200);
        await a.CallAt("other traveler starts trip", "POST", trips + "/{tripId}/start", [trip], other.AccessToken,
            new { rowVersion = Convert.FromBase64String(tripDetail.Str("rowVersion")) }, 404);

        // Concurrency: stale row versions are rejected and nothing changes.
        await a.CallAt("stale trip version", "POST", trips + "/{tripId}/start", [trip], owner.AccessToken,
            new { rowVersion = new byte[8] }, 409);
        a.Assert(await c.Seed.QueryAsync(db => db.Trips.Where(t => t.TripId == trip).Select(t => t.Status).SingleAsync()) == "Saved",
            "stale start left the trip Saved");

        // Validation: problem+json with field errors, nothing persisted.
        var invalid = await a.Call("invalid HelpMe category", "POST", "/api/v1/help-requests", owner.AccessToken, new
        {
            categoryCode = "NOT_APPROVED", urgency = "NORMAL", details = "LiveCheck invalid category request.",
            latitude = Lat, longitude = Lon, locationCapturedAt = DateTimeOffset.UtcNow.AddSeconds(-2),
            locationSharingConsent = true, idempotencyKey = c.Key("invalid")
        }, 400);
        a.Assert(invalid.ContentType == "application/problem+json" && invalid.Body.Contains("INVALID_CATEGORY"),
            "validation failure is problem+json with a field code");
        await a.CallAt("page size above limit", "GET", trips, ["page=1&pageSize=500"], owner.AccessToken, null, 400);

        // Rollback and outbox consistency: a rejected second active request writes nothing.
        var first = await a.Call("create help request", "POST", "/api/v1/help-requests", owner.AccessToken, new
        {
            categoryCode = "LANGUAGE", urgency = "NORMAL", details = "LiveCheck rollback probe request.",
            latitude = Lat, longitude = Lon, locationCapturedAt = DateTimeOffset.UtcNow.AddSeconds(-2),
            locationSharingConsent = true, idempotencyKey = c.Key("first")
        }, 201);
        async Task<(int Requests, int Outbox, int History)> Counts() => await c.Seed.QueryAsync(async db => (
            await db.HelpRequests.CountAsync(r => r.RequesterUserId == owner.Id),
            await db.OutboxEvents.CountAsync(e => e.ActorUserId == owner.Id),
            await db.HelpStatusHistories.CountAsync(h => h.ActorUserId == owner.Id)));
        var before = await Counts();
        var second = await a.Call("second active request rejected", "POST", "/api/v1/help-requests", owner.AccessToken, new
        {
            categoryCode = "LANGUAGE", urgency = "NORMAL", details = "LiveCheck second request must roll back.",
            latitude = Lat, longitude = Lon, locationCapturedAt = DateTimeOffset.UtcNow.AddSeconds(-2),
            locationSharingConsent = true, idempotencyKey = c.Key("second")
        }, 409);
        a.Assert(second.Body.Contains("ACTIVE_REQUEST_EXISTS"), "conflict code ACTIVE_REQUEST_EXISTS");
        a.Assert(await Counts() == before, "rejected request rolled back: no request, outbox or history rows added");
        await a.CallAt("cancel probe request", "POST", "/api/v1/help-requests/{requestId}/cancel", [first.Id("requestId")], owner.AccessToken,
            new { reason = "LiveCheck cleanup", expectedVersion = first.Str("version"), idempotencyKey = c.Key("cleanup") }, 200);
        await a.CallAt("stale help-request version", "POST", "/api/v1/help-requests/{requestId}/cancel", [first.Id("requestId")], owner.AccessToken,
            new { reason = "LiveCheck stale", expectedVersion = first.Str("version"), idempotencyKey = c.Key("stale") }, 409);
    }

    // ------------------------------------------------------------------ Service Provider
    public static async Task ServiceProviderAsync(Ctx c)
    {
        var a = c.Api;
        var categoryId = await c.Seed.ActiveCategoryAsync("livecheck-provider-" + c.Seed.Run);
        var newcomer = await c.UserAsync("sp-newcomer", UserRole.ServiceProvider);
        var established = await c.UserAsync("sp-established", UserRole.ServiceProvider);
        var providerId = await c.Seed.ProviderProfileAsync(established.Id, "Approved", "established");
        var seededListing = await c.Seed.ListingAsync(providerId, categoryId, "seeded listing");
        var seededMedia = await c.Seed.ListingMediaAsync(seededListing);
        var traveler = await c.UserAsync("sp-traveler");
        const string root = "/api/v1/provider";

        await a.Call("anonymous", "GET", root + "/me", null, null, 401);
        await a.Call("wrong role", "GET", root + "/me", traveler.AccessToken, null, 403);
        await a.Call("local lens anonymous", "GET", "/api/v1/local-lens/listings", null, null, 401);
        await a.Call("local lens is for travelers", "GET", "/api/v1/local-lens/listings", newcomer.AccessToken, null, 403);
        await a.Call("local lens categories", "GET", "/api/v1/local-lens/categories", traveler.AccessToken, null, 200);
        await a.CallAt("local lens listings", "GET", "/api/v1/local-lens/listings", ["page=1&pageSize=20"], traveler.AccessToken, null, 200);
        await a.CallAt("local lens rejects a bad page size", "GET", "/api/v1/local-lens/listings", ["pageSize=500"], traveler.AccessToken, null, 400);
        await a.CallAt("local lens hides a draft listing", "GET", "/api/v1/local-lens/listings/{listingId}", [seededListing], traveler.AccessToken, null, 404);
        await a.CallAt("local lens hides the image of a draft listing", "GET", "/api/v1/local-lens/listings/{listingId}/media/{mediaId}", [seededListing, seededMedia], traveler.AccessToken, null, 404);
        await a.CallAt("local lens filters by place", "GET", "/api/v1/local-lens/listings", ["attractionId=" + Guid.NewGuid() + "&page=1&pageSize=20"], traveler.AccessToken, null, 200);
        await a.Call("service categories", "GET", "/api/v1/service-categories", newcomer.AccessToken, null, 200);
        await a.Call("account", "GET", root + "/account", newcomer.AccessToken, null, 200);
        await a.Call("profile before creation", "GET", root + "/me", newcomer.AccessToken, null, 404);
        var created = await a.Call("create profile", "POST", root + "/me", newcomer.AccessToken,
            new { businessName = "LiveCheck Business " + c.Seed.Run, description = "Synthetic provider" }, 201, 200);
        var me = await a.Call("profile", "GET", root + "/me", newcomer.AccessToken, null, 200);
        var patched = await a.Call("update profile", "PATCH", root + "/me", newcomer.AccessToken,
            new { businessName = "LiveCheck Business Renamed " + c.Seed.Run, expectedVersion = me.Str("version") }, 200);
        // Submission: Draft/ChangesRequested profiles with a description are accepted (PendingReview).
        await a.Call("submit profile", "POST", root + "/me/submit", newcomer.AccessToken,
            new { expectedVersion = patched.Str("version") }, 200);
        _ = created;

        var e = established.AccessToken;
        await a.CallAt("listings", "GET", root + "/listings", ["page=1&pageSize=20"], e, null, 200);
        var listing = await a.Call("create listing", "POST", root + "/listings", e, new
        {
            categoryId, listingType = "Service", title = "LiveCheck Listing " + c.Seed.Run, description = "Synthetic listing",
            locationLabel = "Synthetic area", priceMin = 10m, priceMax = 20m, currencyCode = "LKR"
        }, 201, 200);
        var listingId = listing.Id("listingId");
        var got = await a.CallAt("listing detail", "GET", root + "/listings/{listingId}", [listingId], e, null, 200);
        var updated = await a.CallAt("update listing", "PATCH", root + "/listings/{listingId}", [listingId], e,
            new { title = "LiveCheck Listing Renamed " + c.Seed.Run, expectedVersion = got.Str("version") }, 200);
        await a.CallAt("submit listing", "POST", root + "/listings/{listingId}/submit", [listingId], e,
            new { expectedVersion = updated.Str("version") }, 200);
        await a.Call("dashboard summary", "GET", root + "/dashboard/summary", e, null, 200);

        await a.Call("documents", "GET", root + "/documents", e, null, 200);
        await a.Call("upload document (no storage)", "POST", root + "/documents", e,
            Multipart(("documentType", "BUSINESS_REGISTRATION"), ("expectedVersion", null)), 503);
        var media = await a.CallAt("listing media", "GET", root + "/listings/{listingId}/media", [seededListing], e, null, 200);
        a.Assert(media.Body.Contains(seededMedia.ToString(), StringComparison.OrdinalIgnoreCase), "seeded media listed");
        // Ownership is checked before storage: another provider gets 404, the owner gets 503 (no file reader here).
        await a.CallAt("media content of another provider's listing", "GET", root + "/listings/{listingId}/media/{mediaId}/content",
            [seededListing, seededMedia], newcomer.AccessToken, null, 404);
        await a.CallAt("media content (no storage)", "GET", root + "/listings/{listingId}/media/{mediaId}/content",
            [seededListing, seededMedia], e, null, 503);
        var places = await a.CallAt("places for listings", "GET", root + "/places", ["search=a"], e, null, 200);
        a.Assert(places.Body.TrimStart().StartsWith('['), "places returns a list");
        await a.CallAt("places rejects a long search", "GET", root + "/places", ["search=" + new string('x', 101)], e, null, 400);
        await a.CallAt("upload media (no storage)", "POST", root + "/listings/{listingId}/media", [seededListing], e,
            Multipart(("expectedVersion", null)), 503);
        var seededVersion = await c.Seed.QueryAsync(db => db.Set<ProviderListing>().Where(l => l.ListingId == seededListing)
            .Select(l => l.RowVersion).SingleAsync());
        await a.CallAt("delete media (no storage)", "DELETE", root + "/listings/{listingId}/media/{mediaId}",
            [seededListing, seededMedia, "expectedVersion=" + Uri.EscapeDataString(Convert.ToBase64String(seededVersion))], e, null, 503);
    }

    private static MultipartFormDataContent Multipart(params (string Name, string? Value)[] fields)
    {
        // A minimal valid PNG signature so content sniffing accepts it; storage then fails closed.
        byte[] png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0x0D, 0x49, 0x48, 0x44, 0x52, 0, 0, 0, 1, 0, 0, 0, 1, 8, 6, 0, 0, 0, 0x1F, 0x15, 0xC4, 0x89];
        var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(png);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        form.Add(file, "file", "livecheck.png");
        foreach (var (name, value) in fields)
            if (value is not null) form.Add(new StringContent(value), name);
        return form;
    }

    // ------------------------------------------------------------------ Home, Profile & Settings
    public static async Task HomeProfileAsync(Ctx c)
    {
        var a = c.Api;
        var cat = c.Catalogue ??= await c.Seed.TripCatalogueAsync();
        var traveler = await c.UserAsync("home-traveler");
        var provider = await c.UserAsync("home-provider", UserRole.ServiceProvider);
        await c.Seed.TripAsync(traveler.Id, cat, 4);
        var t = traveler.AccessToken;
        const string root = "/api/v1/me";

        await a.Call("anonymous", "GET", root + "/home", null, null, 401);
        await a.Call("wrong role", "GET", root + "/home", provider.AccessToken, null, 403);
        var home = await a.Call("home dashboard", "GET", root + "/home", t, null, 200);
        a.Assert(home.Body.Contains("LiveCheck trip " + c.Seed.Run), "home shows the Trip Planning upcoming trip (adapter)");

        await a.Call("profile before creation", "GET", root + "/profile/details", t, null, 404);
        await a.Call("create profile", "POST", root + "/profile/details", t,
            new { displayName = "LiveCheck " + c.Seed.Run, countryCode = "LK", city = "Colombo", bio = "Synthetic" }, 201);
        var profile = await a.Call("profile", "GET", root + "/profile/details", t, null, 200);
        await a.Call("update profile", "PUT", root + "/profile/details", t, new
        {
            displayName = "LiveCheck Renamed " + c.Seed.Run, countryCode = "LK", city = "Kandy", bio = "Synthetic",
            rowVersion = profile.Str("rowVersion")
        }, 200);

        await a.Call("preferences", "GET", root + "/settings/preferences", t, null, 200);
        await a.Call("update preferences", "PUT", root + "/settings/preferences", t, new { preferredLanguageCode = "en", theme = "Dark" }, 200);
        await a.Call("helping mode", "GET", root + "/settings/helping-mode", t, null, 200);

        var contact = await a.Call("create emergency contact", "POST", root + "/emergency-contacts", t,
            new { name = "LiveCheck Contact", phoneNumber = "+94770000000", countryCode = "LK" }, 201);
        var contactId = contact.Id("contactId");
        await a.Call("emergency contacts", "GET", root + "/emergency-contacts", t, null, 200);
        await a.CallAt("emergency contact", "GET", root + "/emergency-contacts/{contactId}", [contactId], t, null, 200);
        await a.CallAt("update emergency contact", "PUT", root + "/emergency-contacts/{contactId}", [contactId], t,
            new { name = "LiveCheck Contact 2", phoneNumber = "+94770000001", countryCode = "LK" }, 200);
        await a.CallAt("delete emergency contact", "DELETE", root + "/emergency-contacts/{contactId}", [contactId], t, null, 204);

        await a.Call("interests", "GET", root + "/interests", t, null, 200);
        await a.Call("update interests", "PUT", root + "/interests", t, new { interestIds = cat.Interests }, 200);
        await a.CallAt("save place", "PUT", root + "/saved-places/{attractionId}", [cat.Attractions[0]], t, null, 204, 200);
        await a.Call("saved places", "GET", root + "/saved-places", t, null, 200);
        await a.CallAt("unsave place", "DELETE", root + "/saved-places/{attractionId}", [cat.Attractions[0]], t, null, 204);
    }
}
