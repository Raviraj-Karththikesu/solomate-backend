using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Solo_Mate_backend.Interfaces.Services;
using Solo_Mate_backend.Services.TripPlanning;
using Solo_Mate_backend.Services.TripPlanning.GoogleMaps;

// Google Maps adapter tests. A scripted HttpMessageHandler stands in for Google:
// no network, no real key, no billing. The key below is a synthetic placeholder.
const string SyntheticKey = "SYNTHETIC-TEST-KEY-not-a-google-credential";
var passed = 0;
var tests = new List<(string Name, Func<Task> Run)>();
void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
void Test(string name, Func<Task> run) => tests.Add((name, run));

(ServiceProvider Provider, ScriptedHandler Handler) Build(Dictionary<string, string?>? overrides = null, TimeSpan? delay = null)
{
    var settings = new Dictionary<string, string?>
    {
        ["GoogleMaps:Routes:Enabled"] = "true", ["GoogleMaps:Places:Enabled"] = "true", ["GoogleMaps:ApiKey"] = SyntheticKey,
        ["GoogleMaps:TimeoutSeconds"] = "1"
    };
    foreach (var (k, v) in overrides ?? new()) settings[k] = v;
    var handler = new ScriptedHandler { Delay = delay };
    var services = new ServiceCollection();
    services.AddLogging();
    services.AddTripPlanningModule(TripPlanningApprovedPolicies.CreateWritePolicy(),
        TripPlanningApprovedPolicies.CreateLifecyclePolicy(), TripPlanningApprovedPolicies.CreateSchedulingOptions());
    services.AddGoogleMapsIntegration(new ConfigurationBuilder().AddInMemoryCollection(settings).Build());
    services.AddHttpClient(GoogleMapsOptions.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => handler);
    return (services.BuildServiceProvider(), handler);
}

var origin = new PublicRouteWaypoint(6.8667, 81.0466);
var stopA = new PublicRouteWaypoint(6.8768, 81.0608, Guid.NewGuid());
var destination = new PublicRouteWaypoint(6.9497, 81.0083);

async Task<Solo_Mate_backend.DTOs.TripPlanning.RouteEstimateResponse> Route(ScriptedHandler handler, ServiceProvider sp,
    HttpStatusCode status, string body, IReadOnlyList<PublicRouteWaypoint>? stops = null, string mode = "DRIVE")
{
    handler.Respond(status, body);
    using var scope = sp.CreateScope();
    return await scope.ServiceProvider.GetRequiredService<IRoutingService>()
        .ComputeAsync(origin, destination, stops ?? new[] { stopA }, mode);
}

const string TwoLegs = """
{"routes":[{"distanceMeters":13600,"duration":"7800s","polyline":{"encodedPolyline":"abc~def"},
 "legs":[{"distanceMeters":5000,"duration":"600s"},{"distanceMeters":8600,"duration":"1200.4s"}]}]}
""";

// ---------- Routes: request contract ----------
Test("Routes request: POST computeRoutes with key header, minimal field mask and manual order", async () =>
{
    var (sp, handler) = Build();
    await Route(handler, sp, HttpStatusCode.OK, TwoLegs);
    var request = handler.Requests.Single();
    Require(request.Method == HttpMethod.Post && request.Url == "https://routes.googleapis.com/directions/v2:computeRoutes", "url");
    Require(request.Headers["X-Goog-Api-Key"] == SyntheticKey, "key header");
    Require(request.Headers["X-Goog-FieldMask"] ==
        "routes.distanceMeters,routes.duration,routes.polyline.encodedPolyline,routes.legs.distanceMeters,routes.legs.duration", "field mask");
    using var body = JsonDocument.Parse(request.Body!);
    var root = body.RootElement;
    Require(root.GetProperty("travelMode").GetString() == "DRIVE" && root.GetProperty("routingPreference").GetString() == "TRAFFIC_UNAWARE" &&
            root.GetProperty("units").GetString() == "METRIC" && !root.GetProperty("computeAlternativeRoutes").GetBoolean(), "options");
    Require(!root.TryGetProperty("optimizeWaypointOrder", out _), "no billed waypoint optimization");
    Require(root.GetProperty("intermediates").GetArrayLength() == 1 &&
            Math.Abs(root.GetProperty("origin").GetProperty("location").GetProperty("latLng").GetProperty("latitude").GetDouble() - 6.8667) < 1e-9,
        "waypoints in manual order");
    Require(!request.Url.Contains(SyntheticKey), "key not in URL");
});

// ---------- Routes: parsing ----------
Test("Routes success: per-leg values, totals from legs, polyline and estimate warnings", async () =>
{
    var (sp, handler) = Build();
    var r = await Route(handler, sp, HttpStatusCode.OK, TwoLegs);
    Require(r.RouteStatus == "Available" && r.Source == "GoogleRoutes" && r.TravelMode == "DRIVE", "status");
    Require(r.DistanceMeters == 13600 && r.DurationSeconds == 600 + 1201, $"totals {r.DistanceMeters}/{r.DurationSeconds}");
    Require(r.EncodedPolyline == "abc~def" && r.LegResults.Count == 2 && r.LegResults[0].ToAttractionId == stopA.AttractionId, "legs");
    Require(r.Warnings.Contains("No live traffic information included."), "estimate warning");
});

Test("Routes: a zero-length leg omitted by proto3 JSON counts as 0 m only when its duration exists", async () =>
{
    var (sp, handler) = Build();
    var r = await Route(handler, sp, HttpStatusCode.OK,
        """{"routes":[{"legs":[{"duration":"0s"},{"distanceMeters":800,"duration":"90s"}],"polyline":{"encodedPolyline":"x"}}]}""");
    Require(r.RouteStatus == "Available" && r.LegResults[0].DistanceMeters == 0 && r.DistanceMeters == 800, "zero leg");
});

Test("Routes: a leg without duration makes the route Partial with no totals or polyline", async () =>
{
    var (sp, handler) = Build();
    var r = await Route(handler, sp, HttpStatusCode.OK,
        """{"routes":[{"legs":[{"distanceMeters":5000,"duration":"600s"},{"distanceMeters":8600}],"polyline":{"encodedPolyline":"x"}}]}""");
    Require(r.RouteStatus == "Partial" && r.DistanceMeters is null && r.DurationSeconds is null && r.EncodedPolyline is null &&
            r.LegResults[1].Status == "Unavailable", "partial");
});

foreach (var (label, body) in new[]
{
    ("leg count mismatch", """{"routes":[{"legs":[{"distanceMeters":5000,"duration":"600s"}]}]}"""),
    ("no routes", "{}"),
    ("malformed duration", """{"routes":[{"legs":[{"duration":"ten minutes"},{"duration":"-5s"}]}]}""")
})
{
    Test("Routes: " + label + " -> Unavailable, nothing invented", async () =>
    {
        var (sp, handler) = Build();
        var r = await Route(handler, sp, HttpStatusCode.OK, body);
        Require(r.RouteStatus == "Unavailable" && r.DistanceMeters is null && r.DurationSeconds is null && r.EncodedPolyline is null, "unavailable");
    });
}

foreach (var (status, fragment) in new[]
{
    (HttpStatusCode.BadRequest, "rejected"), (HttpStatusCode.Forbidden, "authorization failed"),
    ((HttpStatusCode)429, "usage limit"), (HttpStatusCode.InternalServerError, "HTTP 500")
})
{
    Test($"Routes HTTP {(int)status} -> Unavailable with sanitized warning", async () =>
    {
        var (sp, handler) = Build();
        var r = await Route(handler, sp, status, "{\"error\":{\"message\":\"API key " + SyntheticKey + " invalid\"}}");
        Require(r.RouteStatus == "Unavailable" && r.Warnings.Single().Contains(fragment), "warning " + r.Warnings.Single());
        Require(r.Warnings.All(w => !w.Contains(SyntheticKey)), "provider body (and key) not echoed");
    });
}

Test("Routes: timeout -> Unavailable", async () =>
{
    var (sp, handler) = Build(delay: TimeSpan.FromSeconds(3));
    var r = await Route(handler, sp, HttpStatusCode.OK, TwoLegs);
    Require(r.RouteStatus == "Unavailable" && r.Warnings.Single() == "Routing request timed out.", "timeout");
});

Test("Routes: transport failure and malformed JSON -> Unavailable", async () =>
{
    var (sp, handler) = Build();
    handler.Throw = true;
    var r1 = await Route(handler, sp, HttpStatusCode.OK, TwoLegs);
    handler.Throw = false;
    var r2 = await Route(handler, sp, HttpStatusCode.OK, "{not json");
    Require(r1.RouteStatus == "Unavailable" && r2.RouteStatus == "Unavailable", "unavailable");
});

Test("Routes: caller cancellation propagates", async () =>
{
    var (sp, handler) = Build(delay: TimeSpan.FromSeconds(3));
    handler.Respond(HttpStatusCode.OK, TwoLegs);
    using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
    using var scope = sp.CreateScope();
    try
    {
        await scope.ServiceProvider.GetRequiredService<IRoutingService>().ComputeAsync(origin, destination, new[] { stopA }, "DRIVE", cts.Token);
        throw new InvalidOperationException("not cancelled");
    }
    catch (OperationCanceledException) { }
});

Test("Routes: app-facing validation matches existing adapters; >25 stops is Unavailable without a call", async () =>
{
    var (sp, handler) = Build();
    foreach (var call in new Func<Task>[]
    {
        () => Route(handler, sp, HttpStatusCode.OK, TwoLegs, mode: "WALK"),
        () => Route(handler, sp, HttpStatusCode.OK, TwoLegs, new[] { new PublicRouteWaypoint(91, 0) }),
        () => Route(handler, sp, HttpStatusCode.OK, TwoLegs, Enumerable.Repeat(stopA, 49).ToArray())
    })
    {
        try { await call(); throw new InvalidOperationException("accepted"); }
        catch (ValidationException) { }
    }
    var before = handler.Requests.Count;
    var r = await Route(handler, sp, HttpStatusCode.OK, TwoLegs, Enumerable.Repeat(stopA, 26).ToArray());
    Require(r.RouteStatus == "Unavailable" && handler.Requests.Count == before && r.LegResults.Count == 27, "provider limit");
});

// ---------- Places ----------
async Task<T> Places<T>(ServiceProvider sp, Func<IPlaceDetailsProvider, Task<T>> call)
{
    using var scope = sp.CreateScope();
    return await call(scope.ServiceProvider.GetRequiredService<IPlaceDetailsProvider>());
}

Test("Places details: GET with field mask, language/region; maps provider fields", async () =>
{
    var (sp, handler) = Build();
    handler.Respond(HttpStatusCode.OK, """
        {"id":"ChIJ-synthetic_1","displayName":{"text":"Nine Arch Bridge","languageCode":"en"},
         "formattedAddress":"Demodara, Sri Lanka","location":{"latitude":6.8768,"longitude":81.0608},
         "googleMapsUri":"https://maps.google.com/?cid=1"}
        """);
    var place = await Places(sp, p => p.GetPlaceAsync("ChIJ-synthetic_1"));
    var request = handler.Requests.Single();
    Require(request.Method == HttpMethod.Get &&
            request.Url == "https://places.googleapis.com/v1/places/ChIJ-synthetic_1?languageCode=en&regionCode=LK", "url " + request.Url);
    Require(request.Headers["X-Goog-FieldMask"] == "id,displayName,formattedAddress,location,googleMapsUri" &&
            request.Headers["X-Goog-Api-Key"] == SyntheticKey, "headers");
    Require(place.Status == "Available" && place.DisplayName == "Nine Arch Bridge" && place.Latitude == 6.8768 && place.Source == "GooglePlaces", "mapping");
});

Test("Places details: unsafe identifiers rejected without a call", async () =>
{
    var (sp, handler) = Build();
    foreach (var id in new[] { "", "../admin", "abc/def", "id?x=1", new string('a', 513) })
    {
        try { await Places(sp, p => p.GetPlaceAsync(id)); throw new InvalidOperationException("accepted " + id); }
        catch (ValidationException) { }
    }
    Require(handler.Requests.Count == 0, "no request");
});

Test("Places details: 404 and missing location -> Unavailable", async () =>
{
    var (sp, handler) = Build();
    handler.Respond(HttpStatusCode.NotFound, "{}");
    var missing = await Places(sp, p => p.GetPlaceAsync("ChIJmissing"));
    handler.Respond(HttpStatusCode.OK, """{"id":"ChIJnoloc","displayName":{"text":"X"}}""");
    var incomplete = await Places(sp, p => p.GetPlaceAsync("ChIJnoloc"));
    Require(missing.Status == "Unavailable" && missing.Warnings.Single().Contains("not found") &&
            incomplete.Status == "Unavailable" && incomplete.Latitude is null, "unavailable");
});

Test("Places text search: body with bias circle and region; drops incomplete places", async () =>
{
    var (sp, handler) = Build();
    handler.Respond(HttpStatusCode.OK, """
        {"places":[{"id":"ChIJa","displayName":{"text":"Ella Rock"},"location":{"latitude":6.85,"longitude":81.04}},
                   {"id":"ChIJb","displayName":{"text":"No location"}}]}
        """);
    var result = await Places(sp, p => p.SearchTextAsync("Ella Rock", 6.8667, 81.0466, 5000));
    var request = handler.Requests.Single();
    using var body = JsonDocument.Parse(request.Body!);
    Require(request.Url == "https://places.googleapis.com/v1/places:searchText" &&
            body.RootElement.GetProperty("regionCode").GetString() == "LK" &&
            body.RootElement.GetProperty("locationBias").GetProperty("circle").GetProperty("radius").GetDouble() == 5000, "request");
    Require(request.Headers["X-Goog-FieldMask"].StartsWith("places.id,"), "mask");
    Require(result.Status == "Available" && result.Places.Count == 1 && result.Places[0].PlaceId == "ChIJa", "mapping");
});

Test("Places text search: empty answer is Available with a warning; bad bias rejected", async () =>
{
    var (sp, handler) = Build();
    handler.Respond(HttpStatusCode.OK, "{}");
    var empty = await Places(sp, p => p.SearchTextAsync("nothing here", null, null, null));
    Require(empty.Status == "Available" && empty.Places.Count == 0 && empty.Warnings.Count == 1, "empty");
    foreach (var call in new Func<Task>[]
    {
        () => Places(sp, p => p.SearchTextAsync("Ella", 6.8, 81.0, 60000)),
        () => Places(sp, p => p.SearchTextAsync("Ella", 6.8, null, 1000)),
        () => Places(sp, p => p.SearchTextAsync(" ", null, null, null))
    })
    {
        try { await call(); throw new InvalidOperationException("accepted"); }
        catch (ValidationException) { }
    }
});

Test("Places: HTTP 429 -> Unavailable usage limit", async () =>
{
    var (sp, handler) = Build();
    handler.Respond((HttpStatusCode)429, "{}");
    var result = await Places(sp, p => p.SearchTextAsync("Ella", null, null, null));
    Require(result.Status == "Unavailable" && result.Warnings.Single().Contains("usage limit"), "429");
});

// ---------- Registration ----------
Test("Registration: disabled keeps the Unavailable routing default and no Places provider", async () =>
{
    var (sp, _) = Build(new() { ["GoogleMaps:Routes:Enabled"] = "false", ["GoogleMaps:Places:Enabled"] = "false", ["GoogleMaps:ApiKey"] = null });
    using var scope = sp.CreateScope();
    Require(scope.ServiceProvider.GetRequiredService<IRoutingService>() is UnavailableTripRoutingService, "routing default");
    Require(scope.ServiceProvider.GetService<IPlaceDetailsProvider>() is null, "no places");
    await Task.CompletedTask;
});

foreach (var (label, overrides) in new (string, Dictionary<string, string?>)[]
{
    ("missing key", new() { ["GoogleMaps:ApiKey"] = null }),
    ("placeholder-length key", new() { ["GoogleMaps:ApiKey"] = "short" }),
    ("key with whitespace", new() { ["GoogleMaps:ApiKey"] = "SYNTHETIC KEY WITH SPACES 123456" }),
    ("bad timeout", new() { ["GoogleMaps:TimeoutSeconds"] = "0" }),
    ("bad region", new() { ["GoogleMaps:RegionCode"] = "lk" })
})
{
    Test("Registration fails closed: " + label, async () =>
    {
        try { Build(overrides); throw new InvalidOperationException("accepted"); }
        catch (InvalidOperationException e) when (e.Message != "accepted") { }
        await Task.CompletedTask;
    });
}

Test("Registration: enabled replaces routing with GoogleRoutesService and adds GooglePlacesService", async () =>
{
    var (sp, _) = Build();
    using var scope = sp.CreateScope();
    Require(scope.ServiceProvider.GetRequiredService<IRoutingService>() is GoogleRoutesService, "routes");
    Require(scope.ServiceProvider.GetRequiredService<IPlaceDetailsProvider>() is GooglePlacesService, "places");
    Require(scope.ServiceProvider.GetServices<IRoutingService>().Count() == 1, "single routing registration");
    await Task.CompletedTask;
});

// ---------- Dual-stack connection fallback (real loopback sockets, no internet) ----------
static (System.Net.Sockets.TcpListener Listener, int Port) Listen()
{
    var listener = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
    listener.Start();
    return (listener, ((IPEndPoint)listener.LocalEndpoint).Port);
}
static int ClosedPort()
{
    var (listener, port) = Listen();
    listener.Stop();
    return port;
}
static async Task<T> Throws<T>(Func<Task> action) where T : Exception
{
    try { await action(); }
    catch (T expected) { return expected; }
    throw new InvalidOperationException("Expected " + typeof(T).Name + " but nothing was thrown.");
}

Test("Connector: an unreachable first address falls back to the reachable one within the attempt window", async () =>
{
    var (listener, port) = Listen();
    try
    {
        // 100::/64 is the IPv6 discard prefix: unreachable (black-holed or no route); IPv4 loopback works.
        var addresses = new[] { IPAddress.Parse("100::1"), IPAddress.Loopback };
        var started = DateTime.UtcNow;
        await using var stream = await DualStackConnector.ConnectToAnyAsync(addresses, port, TimeSpan.FromMilliseconds(400), default);
        Require(DateTime.UtcNow - started < TimeSpan.FromSeconds(3), "fallback must cost the attempt window, not the OS connect timeout");
        using var accepted = await listener.AcceptTcpClientAsync();
        Require(accepted.Connected, "the reachable address was connected");
    }
    finally { listener.Stop(); }
});

Test("Connector: families alternate so IPv4 is tried before a second dead IPv6 address", async () =>
{
    var (listener, port) = Listen();
    try
    {
        var addresses = new[] { IPAddress.Parse("100::1"), IPAddress.Parse("100::2"), IPAddress.Loopback };
        var started = DateTime.UtcNow;
        await using var stream = await DualStackConnector.ConnectToAnyAsync(addresses, port, TimeSpan.FromMilliseconds(600), default);
        // Order is 100::1, loopback, 100::2: at most one dead attempt (600 ms) before the connection.
        Require(DateTime.UtcNow - started < TimeSpan.FromMilliseconds(1100), "must not wait on the second IPv6 address");
    }
    finally { listener.Stop(); }
});

Test("Connector: when every address fails an IOException carries the last failure", async () =>
{
    var port = ClosedPort();
    var failure = await Throws<IOException>(async () =>
        await DualStackConnector.ConnectToAnyAsync(new[] { IPAddress.Loopback, IPAddress.Loopback }, port, TimeSpan.FromMilliseconds(400), default));
    Require(failure.InnerException is not null, "the last failure is preserved");
});

Test("Connector: no addresses -> IOException", async () =>
{
    await Throws<IOException>(async () =>
        await DualStackConnector.ConnectToAnyAsync(Array.Empty<IPAddress>(), 443, TimeSpan.FromSeconds(1), default));
});

Test("Connector: caller cancellation propagates unchanged and is not retried on other addresses", async () =>
{
    using var cts = new CancellationTokenSource();
    cts.Cancel();
    await Throws<OperationCanceledException>(async () =>
        await DualStackConnector.ConnectToAnyAsync(new[] { IPAddress.Loopback }, 443, TimeSpan.FromSeconds(5), cts.Token));
});

Test("Registration: the Google HTTP client uses the dual-stack connect callback", async () =>
{
    var settings = new Dictionary<string, string?> { ["GoogleMaps:Routes:Enabled"] = "true", ["GoogleMaps:ApiKey"] = SyntheticKey };
    var services = new ServiceCollection();
    services.AddLogging();
    services.AddTripPlanningModule(TripPlanningApprovedPolicies.CreateWritePolicy(),
        TripPlanningApprovedPolicies.CreateLifecyclePolicy(), TripPlanningApprovedPolicies.CreateSchedulingOptions());
    services.AddGoogleMapsIntegration(new ConfigurationBuilder().AddInMemoryCollection(settings).Build());
    var provider = services.BuildServiceProvider();
    using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(GoogleMapsOptions.HttpClientName);
    var options = provider.GetRequiredService<Microsoft.Extensions.Options.IOptionsMonitor<Microsoft.Extensions.Http.HttpClientFactoryOptions>>()
        .Get(GoogleMapsOptions.HttpClientName);
    var builder = new StubHandlerBuilder(provider);
    foreach (var action in options.HttpMessageHandlerBuilderActions) action(builder);
    Require(builder.PrimaryHandler is SocketsHttpHandler { ConnectCallback: not null },
        "primary handler is a SocketsHttpHandler with the dual-stack ConnectCallback");
    await Task.CompletedTask;
});

foreach (var (name, run) in tests)
{
    try { await run(); passed++; Console.WriteLine("PASS " + name); }
    catch (Exception e) { Console.WriteLine("FAIL " + name + " :: " + e.GetType().Name + ": " + e.Message); }
}
Console.WriteLine($"Google Maps adapter results: {passed}/{tests.Count} passed; {tests.Count - passed} failed");
Console.WriteLine("Network: NONE (scripted handler) | Real credentials: NONE | Billing: NONE | LIVE_EXECUTION: NOT RUN (no approved key)");
return passed == tests.Count ? 0 : 1;

internal sealed class StubHandlerBuilder(IServiceProvider services) : Microsoft.Extensions.Http.HttpMessageHandlerBuilder
{
    public override string? Name { get; set; }
    public override HttpMessageHandler PrimaryHandler { get; set; } = new HttpClientHandler();
    public override IList<DelegatingHandler> AdditionalHandlers { get; } = new List<DelegatingHandler>();
    public override IServiceProvider Services { get; } = services;
    public override HttpMessageHandler Build() => PrimaryHandler;
}

internal sealed record CapturedRequest(HttpMethod Method, string Url, Dictionary<string, string> Headers, string? Body);

internal sealed class ScriptedHandler : HttpMessageHandler
{
    private HttpStatusCode _status = HttpStatusCode.OK;
    private string _body = "{}";
    public TimeSpan? Delay { get; init; }
    public bool Throw { get; set; }
    public List<CapturedRequest> Requests { get; } = new();

    public void Respond(HttpStatusCode status, string body) { _status = status; _body = body; }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var headers = request.Headers.ToDictionary(h => h.Key, h => string.Join(",", h.Value));
        Requests.Add(new CapturedRequest(request.Method, request.RequestUri!.ToString(), headers,
            request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken)));
        if (Delay is TimeSpan delay) await Task.Delay(delay, cancellationToken);
        if (Throw) throw new HttpRequestException("synthetic transport failure");
        return new HttpResponseMessage(_status) { Content = new StringContent(_body, Encoding.UTF8, "application/json") };
    }
}
