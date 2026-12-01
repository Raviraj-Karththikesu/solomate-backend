using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Solo_Mate_backend.Controllers;
using Solo_Mate_backend.DTOs.TripPlanning;
using Solo_Mate_backend.Interfaces.Repositories;
using Solo_Mate_backend.Interfaces.Services;
using Solo_Mate_backend.Services.TripPlanning;

// Isolated controller-contract tests. No database, HTTP listener, tokens,
// cloud routing, production configuration, migrations or source mutation.
// This is NOT a substitute for authenticated HTTP/Swagger regression.
const string reportTitle = "SOLOMATE TRIP PLANNING CONTROLLER CONTRACT TESTS";
var id = Guid.NewGuid();
var version = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 };
var passed = 0;
var failed = 0;
var tests = new List<(string Name, Func<Task> Check)>();

void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

T SetUser<T>(T controller, bool authenticated = true) where T : ControllerBase
{
    var context = new DefaultHttpContext();
    if (authenticated)
    {
        context.User = new ClaimsPrincipal(new ClaimsIdentity(
            new[] { new Claim(ClaimTypes.NameIdentifier, id.ToString()) },
            authenticationType: "isolated-controller-test"));
    }
    controller.ControllerContext = new ControllerContext { HttpContext = context };
    return controller;
}

TripsController Trips(TripStub? trip = null, CallerStub? caller = null,
    RouteStub? routing = null, bool authenticated = true) =>
    SetUser(new TripsController(trip ?? new TripStub(), routing ?? new RouteStub(),
        caller ?? new CallerStub(id),
        TripPlanningApprovedPolicies.CreateSchedulingOptions()), authenticated);

TripStopsController Stops(StopStub? service = null,
    CallerStub? caller = null, bool authenticated = true) =>
    SetUser(new TripStopsController(service ?? new StopStub(),
        caller ?? new CallerStub(id)), authenticated);

TripLifecycleController Lifecycle(LifecycleStub? service = null,
    CallerStub? caller = null, bool authenticated = true) =>
    SetUser(new TripLifecycleController(service ?? new LifecycleStub(),
        caller ?? new CallerStub(id)), authenticated);

AttractionsController Attractions(AttractionStub? service = null,
    CallerStub? caller = null, bool authenticated = true) =>
    SetUser(new AttractionsController(service ?? new AttractionStub(),
        caller ?? new CallerStub(id)), authenticated);

void Add(string name, Func<Task> check) => tests.Add((name, check));

Add("Controllers remain explicitly dormant by source attribute", () =>
{
    foreach (var type in new[] { typeof(TripsController), typeof(TripStopsController),
        typeof(TripLifecycleController), typeof(AttractionsController) })
    {
        Require(Attribute.IsDefined(type, typeof(NonControllerAttribute)), type.Name + " not dormant");
        Require(Attribute.IsDefined(type, typeof(AuthorizeAttribute)), type.Name + " not protected");
        Require(!Attribute.IsDefined(type, typeof(AllowAnonymousAttribute)), type.Name + " anonymous");
    }
    return Task.CompletedTask;
});

Add("Anonymous trip listing rejected", async () =>
    Require((await Trips(authenticated: false).GetMyTrips(new(), default)).Result
        is UnauthorizedResult, "Expected 401"));

Add("Traveler eligibility denial rejects trip listing", async () =>
    Require((await Trips(caller: new CallerStub(null)).GetMyTrips(new(), default)).Result
        is ForbidResult, "Expected 403"));

Add("Eligible traveler can list own trips", async () =>
    Require((await Trips().GetMyTrips(new(), default)).Result
        is OkObjectResult, "Expected 200"));

Add("Anonymous trip detail rejected", async () =>
    Require((await Trips(authenticated: false).GetTripDetails(id, default)).Result
        is UnauthorizedResult, "Expected 401"));

Add("Missing trip detail not exposed", async () =>
    Require((await Trips().GetTripDetails(id, default)).Result
        is NotFoundResult, "Expected 404"));

Add("Owned trip detail returned", async () =>
    Require((await Trips(new TripStub { Detail = new TripDetailsDto { TripId = id } })
        .GetTripDetails(id, default)).Result is OkObjectResult, "Expected 200"));

Add("Anonymous trip creation rejected", async () =>
    Require(await Trips(authenticated: false).CreateTrip(new CreateTripRequest(), default)
        is UnauthorizedResult, "Expected 401"));

Add("Create returns 201 and route to detail", async () =>
{
    var service = new TripStub { Create = new(TripWriteOutcome.Success, id, version) };
    var result = await Trips(service).CreateTrip(new CreateTripRequest(), default);
    Require(result is CreatedAtActionResult created &&
        created.ActionName == nameof(TripsController.GetTripDetails), "Expected CreatedAtAction");
});

Add("Create rejects invalid persistence result", async () =>
{
    var service = new TripStub { Create = new(TripWriteOutcome.Success, id, null) };
    try { await Trips(service).CreateTrip(new CreateTripRequest(), default); }
    catch (InvalidOperationException) { return; }
    throw new Exception("Invalid RowVersion incorrectly accepted");
});

Add("Create not-found outcome maps to 404", async () =>
    Require(await Trips(new TripStub { Create = new(TripWriteOutcome.NotFound) })
        .CreateTrip(new CreateTripRequest(), default) is NotFoundResult, "Expected 404"));

Add("Update stale RowVersion maps to conflict", async () =>
    Require(await Trips(new TripStub { Update = new(TripWriteOutcome.ConcurrencyConflict) })
        .UpdateTrip(id, new UpdateTripRequest(), default) is ConflictObjectResult, "Expected 409"));

Add("Update prohibited state maps to conflict", async () =>
    Require(await Trips(new TripStub { Update = new(TripWriteOutcome.InvalidState) })
        .UpdateTrip(id, new UpdateTripRequest(), default) is ConflictObjectResult, "Expected 409"));

Add("Route preview unavailable maps to 503", async () =>
{
    var route = new RouteStub { Result = new RouteEstimateResponse { RouteStatus = "Unavailable" } };
    var response = await Trips(routing: route).GenerateRouteEstimate(new(), default);
    Require(response.Result is ObjectResult value && value.StatusCode == 503, "Expected 503");
});

Add("Route preview conflict maps to 422", async () =>
{
    var route = new RouteStub { Result = new RouteEstimateResponse
        { RouteStatus = "Available", ItineraryStatus = "Conflict" } };
    var response = await Trips(routing: route).GenerateRouteEstimate(new(), default);
    Require(response.Result is UnprocessableEntityObjectResult, "Expected 422");
});

Add("Route preview available maps to 200", async () =>
{
    var route = new RouteStub { Result = new RouteEstimateResponse
        { RouteStatus = "Available", ItineraryStatus = "Complete" } };
    var response = await Trips(routing: route).GenerateRouteEstimate(new(), default);
    Require(response.Result is OkObjectResult, "Expected 200");
});

Add("Anonymous attraction search rejected", async () =>
    Require((await Attractions(authenticated: false).SearchAttractions(new(), default)).Result
        is UnauthorizedResult, "Expected 401"));

Add("Ineligible traveler cannot search attractions", async () =>
    Require((await Attractions(caller: new CallerStub(null)).SearchAttractions(new(), default)).Result
        is ForbidResult, "Expected 403"));

Add("Missing attraction returns 404", async () =>
    Require((await Attractions().GetAttraction(id, default)).Result
        is NotFoundResult, "Expected 404"));

Add("Anonymous attraction stop addition rejected", async () =>
    Require(await Stops(authenticated: false).AddStop(id, new(), default)
        is UnauthorizedResult, "Expected 401"));

Add("Stop addition denies stale version", async () =>
    Require(await Stops(new StopStub { Result = new(TripWriteOutcome.ConcurrencyConflict) })
        .AddStop(id, new(), default) is ConflictObjectResult, "Expected 409"));

Add("Stop reordering denies invalid state", async () =>
    Require(await Stops(new StopStub { Result = new(TripWriteOutcome.InvalidState) })
        .ReorderStops(id, new(), default) is ConflictObjectResult, "Expected 409"));

Add("Stop addition returns successful response", async () =>
    Require(await Stops(new StopStub { Result = new(TripWriteOutcome.Success, id, version) })
        .AddStop(id, new(), default) is OkObjectResult, "Expected 200"));

Add("Anonymous trip lifecycle rejected", async () =>
    Require(await Lifecycle(authenticated: false).StartTrip(id, new(), default)
        is UnauthorizedResult, "Expected 401"));

Add("Cancellation invalid-state outcome maps to 409", async () =>
    Require(await Lifecycle(new LifecycleStub { Result = new(TripWriteOutcome.InvalidState) })
        .CancelTrip(id, new(), default) is ConflictObjectResult, "Expected 409"));

Add("Lifecycle stale version maps to 409", async () =>
    Require(await Lifecycle(new LifecycleStub { Result = new(TripWriteOutcome.ConcurrencyConflict) })
        .StartTrip(id, new(), default) is ConflictObjectResult, "Expected 409"));

Add("Lifecycle start returns successful response", async () =>
    Require(await Lifecycle(new LifecycleStub { Result = new(TripWriteOutcome.Success, id, version) })
        .StartTrip(id, new(), default) is OkObjectResult, "Expected 200"));

Add("Missing required create fields are rejected by DTO validation", () =>
{
    var request = new CreateTripRequest();
    var errors = new List<ValidationResult>();
    Require(!Validator.TryValidateObject(request, new ValidationContext(request),
        errors, true), "Empty trip was accepted");
    Require(errors.Count > 0, "Expected validation errors");
    return Task.CompletedTask;
});

Console.WriteLine("===== " + reportTitle + " =====");
foreach (var (name, check) in tests)
{
    try { await check(); passed++; Console.WriteLine("PASS: " + name); }
    catch (Exception ex)
    {
        failed++;
        Console.WriteLine("FAIL: " + name + " — " + ex.GetType().Name + ": " + ex.Message);
    }
}
Console.WriteLine($"Controller-contract results: {passed}/{tests.Count} passed; {failed} failed");
Console.WriteLine("Database touched: NO | HTTP listener: NO | JWT files changed: NO");
Console.WriteLine("Authenticated HTTP/Swagger and real concurrency: NOT TESTED");
Environment.ExitCode = failed == 0 ? 0 : 1;

sealed class CallerStub(Guid? userId) : ITripPlanningCaller
{
    public Task<Guid?> ResolveTravelerUserIdAsync(ClaimsPrincipal principal,
        CancellationToken cancellationToken = default) => Task.FromResult(userId);
}
sealed class TripStub : ITripService
{
    public TripDetailsDto? Detail { get; init; }
    public TripWriteResult Create { get; init; } = new(TripWriteOutcome.NotFound);
    public TripWriteResult Update { get; init; } = new(TripWriteOutcome.NotFound);
    public Task<PagedResultDto<TripListItemDto>> GetMyTripsAsync(Guid userId, TripListQuery query,
        CancellationToken cancellationToken = default) => Task.FromResult(new PagedResultDto<TripListItemDto>());
    public Task<TripDetailsDto?> GetTripDetailsAsync(Guid userId, Guid tripId,
        CancellationToken cancellationToken = default) => Task.FromResult(Detail);
    public Task<TripWriteResult> CreateTripAsync(Guid userId, CreateTripRequest request,
        CancellationToken cancellationToken = default) => Task.FromResult(Create);
    public Task<TripWriteResult> UpdateTripAsync(Guid userId, Guid tripId, UpdateTripRequest request,
        CancellationToken cancellationToken = default) => Task.FromResult(Update);
    public Task<IReadOnlyList<UpcomingTripSummaryDto>> GetUpcomingTripsAsync(Guid userId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<UpcomingTripSummaryDto>>(Array.Empty<UpcomingTripSummaryDto>());
}
sealed class RouteStub : IRoutePlanningService
{
    public RouteEstimateResponse Result { get; init; } = new() { RouteStatus = "Unavailable" };
    public Task<RouteEstimateResponse> GeneratePreviewAsync(RouteEstimateRequest request,
        SchedulingOptions options, CancellationToken cancellationToken = default) => Task.FromResult(Result);
}
sealed class StopStub : ITripStopService
{
    public TripWriteResult Result { get; init; } = new(TripWriteOutcome.NotFound);
    public Task<TripWriteResult> AddStopAsync(Guid userId, Guid tripId,
        AddTripStopRequest request, CancellationToken cancellationToken = default) => Task.FromResult(Result);
    public Task<TripWriteResult> RemoveStopAsync(Guid userId, Guid tripId,
        RemoveTripStopRequest request, CancellationToken cancellationToken = default) => Task.FromResult(Result);
    public Task<TripWriteResult> ReorderStopsAsync(Guid userId, Guid tripId,
        ReorderTripStopsRequest request, CancellationToken cancellationToken = default) => Task.FromResult(Result);
}
sealed class LifecycleStub : ITripLifecycleService
{
    public TripWriteResult Result { get; init; } = new(TripWriteOutcome.InvalidState);
    public Task<TripWriteResult> ExecuteAsync(Guid userId, Guid tripId,
        TripLifecycleOperation operation, TripLifecycleRequest request,
        CancellationToken cancellationToken = default) => Task.FromResult(Result);
}
sealed class AttractionStub : IAttractionService
{
    public Task<PagedResultDto<AttractionDto>> SearchAsync(AttractionSearchRequest request,
        CancellationToken cancellationToken = default) => Task.FromResult(new PagedResultDto<AttractionDto>());
    public Task<AttractionDto?> GetByIdAsync(Guid attractionId,
        CancellationToken cancellationToken = default) => Task.FromResult<AttractionDto?>(null);
    public Task<IReadOnlyList<CatalogueItemDto>> GetDistrictsAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<CatalogueItemDto>>(Array.Empty<CatalogueItemDto>());
    public Task<IReadOnlyList<CatalogueItemDto>> GetInterestsAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<CatalogueItemDto>>(Array.Empty<CatalogueItemDto>());
}
