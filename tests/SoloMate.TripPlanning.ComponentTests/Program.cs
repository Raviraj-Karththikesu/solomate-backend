
using Solo_Mate_backend.Interfaces.Repositories;
using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Solo_Mate_backend.Services.TripPlanning;
using Solo_Mate_backend.DTOs.TripPlanning;
using Solo_Mate_backend.Interfaces.Services;

int passed = 0;
int failed = 0;

void Run(string name, Action test)
{
    try
    {
        test();
        passed++;

        Console.ForegroundColor = ConsoleColor.Green;
        Console.WriteLine($"PASS: {name}");
    }
    catch (Exception ex)
    {
        failed++;

        Console.ForegroundColor = ConsoleColor.Red;
        Console.WriteLine($"FAIL: {name}");
        Console.WriteLine(ex.Message);
    }
    finally
    {
        Console.ResetColor();
    }
}

static void Require(bool condition, string message)
{
    if (!condition)
        throw new Exception(message);
}

static void Reject<TException>(Action action)
    where TException : Exception
{
    try
    {
        action();
    }
    catch (TException)
    {
        return;
    }

    throw new Exception(
        $"Expected {typeof(TException).Name}.");
}

static IConfiguration Configuration(
    string? key = null,
    string? value = null)
{
    // Synthetic in-memory configuration only.
    // No actual database connection is opened.

    var values = new Dictionary<string, string?>
    {
        ["TripPlanning:LifecycleDependenciesConfirmed"] = "true",

        ["TripPlanning:ApprovedDatabaseServer"] =
            @"(localdb)\MSSQLLocalDB",

        ["TripPlanning:ApprovedDatabaseName"] =
            "TripPlanning_ComponentFixture",

        ["TripPlanning:ApprovedDatabaseGuid"] =
            "11111111-2222-4333-8444-555555555555",

        ["ConnectionStrings:SoloMate"] =
            @"Server=(localdb)\MSSQLLocalDB;" +
            "Database=TripPlanning_ComponentFixture;" +
            "Trusted_Connection=True;" +
            "TrustServerCertificate=True"
    };

    if (key is not null)
        values[key] = value;

    return new ConfigurationBuilder()
        .AddInMemoryCollection(values)
        .Build();
}

var development = new TestEnvironment
{
    EnvironmentName = Environments.Development
};

var production = new TestEnvironment
{
    EnvironmentName = Environments.Production
};

Console.WriteLine(
    "===== TRIP PLANNING COMPONENT TESTS =====");

// TEST 01
Run("One-day trip accepted", () =>
{
    TripPlanningApprovedPolicies.ValidateDuration(
        new DateOnly(2026, 12, 1),
        new DateOnly(2026, 12, 1));
});

// TEST 02
Run("Seven-day trip accepted", () =>
{
    TripPlanningApprovedPolicies.ValidateDuration(
        new DateOnly(2026, 12, 1),
        new DateOnly(2026, 12, 7));
});

// TEST 03
Run("Eight-day trip rejected", () =>
{
    Reject<ValidationException>(() =>
        TripPlanningApprovedPolicies.ValidateDuration(
            new DateOnly(2026, 12, 1),
            new DateOnly(2026, 12, 8)));
});

// TEST 04
Run("Reversed date range rejected", () =>
{
    Reject<ValidationException>(() =>
        TripPlanningApprovedPolicies.ValidateDuration(
            new DateOnly(2026, 12, 5),
            new DateOnly(2026, 12, 1)));
});

// TEST 05
Run("Approved trip and stop initial statuses", () =>
{
    var policy =
        TripPlanningApprovedPolicies.CreateWritePolicy();

    Require(
        policy.InitialTripStatus == "Saved",
        "Initial trip status must be Saved.");

    Require(
        policy.InitialStopStatus == "Pending",
        "Initial stop status must be Pending.");
});

// TEST 06
Run("Approved editable statuses", () =>
{
    var policy =
        TripPlanningApprovedPolicies.CreateWritePolicy();

    Require(
        policy.EditableStatuses.ToHashSet()
            .SetEquals(new[] { "Draft", "Saved" }),
        "Unexpected editable statuses.");
});

// TEST 07
Run("Only DRIVE travel mode approved", () =>
{
    var policy =
        TripPlanningApprovedPolicies.CreateWritePolicy();

    Require(
        policy.AllowedTravelModes.SequenceEqual(
            new[] { "DRIVE" }),
        "Unexpected travel mode.");
});

// TEST 08
Run("Private GPS storage remains disabled", () =>
{
    var policy =
        TripPlanningApprovedPolicies.CreateWritePolicy();

    Require(
        !policy.AllowGpsStorage,
        "Private GPS storage must remain disabled.");
});

// TEST 09
Run("Approved daily scheduling window", () =>
{
    var options =
        TripPlanningApprovedPolicies.CreateSchedulingOptions();

    Require(
        options.DailyStart == new TimeOnly(8, 0),
        "Incorrect daily start.");

    Require(
        options.DailyEnd == new TimeOnly(18, 0),
        "Incorrect daily end.");

    Require(
        options.MaxTripDays == 7,
        "Incorrect maximum duration.");
});

// TEST 10
Run("Approved activity break policy", () =>
{
    var options =
        TripPlanningApprovedPolicies.CreateSchedulingOptions();

    Require(
        options.BreakAfterActivityMinutes == 120,
        "Incorrect break threshold.");

    Require(
        options.BreakMinutes == 15,
        "Incorrect break duration.");
});

// TEST 11
Run("Unapproved overnight assumption disabled", () =>
{
    var options =
        TripPlanningApprovedPolicies.CreateSchedulingOptions();

    Require(
        !options.AllowOvernightAtPreviousStop,
        "Unapproved overnight assumption enabled.");
});

// TEST 12
Run("Cancel and Delete remain unavailable", () =>
{
    var policy =
        TripPlanningApprovedPolicies.CreateLifecyclePolicy();

    Require(!policy.AllowCancelInProgress,
        "In-progress cancellation must remain disabled.");

    Require(policy.DeletableStatuses.Count == 0,
        "No trip status may be deletable.");

    foreach (var status in new[] { "Draft", "Saved", "InProgress", "Cancelled" })
    {
        Require(
            !policy.CanExecute(status, TripLifecycleOperation.Cancel),
            "Cancellation unexpectedly allowed for " + status);

        Require(
            !policy.CanExecute(status, TripLifecycleOperation.Delete),
            "Deletion unexpectedly allowed for " + status);
    }
});

// TEST 13
Run("Production runtime rejected", () =>
{
    Reject<InvalidOperationException>(() =>
        TripPlanningRuntimeGuard.ValidateConfiguration(
            production,
            Configuration(),
            jwtEnabled: true));
});

// TEST 14
Run("Runtime without JWT rejected", () =>
{
    Reject<InvalidOperationException>(() =>
        TripPlanningRuntimeGuard.ValidateConfiguration(
            development,
            Configuration(),
            jwtEnabled: false));
});

// TEST 15
Run("Unconfirmed dependencies do not block other runtime operations", () =>
{
    TripPlanningRuntimeGuard.ValidateConfiguration(
        development,
        Configuration(
            "TripPlanning:LifecycleDependenciesConfirmed",
            "false"),
        jwtEnabled: true);
});

// TEST 16
Run("Missing database GUID rejected", () =>
{
    Reject<InvalidOperationException>(() =>
        TripPlanningRuntimeGuard.ValidateConfiguration(
            development,
            Configuration(
                "TripPlanning:ApprovedDatabaseGuid",
                ""),
            jwtEnabled: true));
});

// TEST 17
Run("Shared SoloMateDb target rejected", () =>
{
    Reject<InvalidOperationException>(() =>
        TripPlanningRuntimeGuard.ValidateConfiguration(
            development,
            Configuration(
                "TripPlanning:ApprovedDatabaseName",
                "SoloMateDb"),
            jwtEnabled: true));
});

// TEST 18
Run("Database catalog mismatch rejected", () =>
{
    Reject<InvalidOperationException>(() =>
        TripPlanningRuntimeGuard.ValidateConfiguration(
            development,
            Configuration(
                "ConnectionStrings:SoloMate",
                @"Server=(localdb)\MSSQLLocalDB;" +
                "Database=WrongDatabase;" +
                "Trusted_Connection=True"),
            jwtEnabled: true));
});

// TEST 19
Run("External SQL server rejected", () =>
{
    Reject<InvalidOperationException>(() =>
        TripPlanningRuntimeGuard.ValidateConfiguration(
            development,
            Configuration(
                "ConnectionStrings:SoloMate",
                "Server=RemoteServer;" +
                "Database=TripPlanning_ComponentFixture;" +
                "Trusted_Connection=True"),
            jwtEnabled: true));
});

// TEST 20
Run("Valid synthetic configuration accepted", () =>
{
    TripPlanningRuntimeGuard.ValidateConfiguration(
        development,
        Configuration(),
        jwtEnabled: true);
});

// ==========================================
// PHASE 31-B: ACTUAL BEHAVIOR TESTS
// ==========================================

var testDate = new DateOnly(2026, 12, 1);

var schedulingOptions =
    TripPlanningApprovedPolicies.CreateSchedulingOptions();

SchedulingStop NewStop(
    int visitMinutes = 60,
    long? travelSeconds = 1800)
{
    return new SchedulingStop(
        Guid.NewGuid(),
        "Synthetic Test Attraction",
        visitMinutes,
        travelSeconds,
        VerifiedHours: null);
}

// TEST 21
Run("Scheduler generates valid Sri Lanka local timing", () =>
{
    var stop = NewStop();

    var result = ItineraryScheduler.Generate(
        testDate, testDate,
        new[] { stop },
        1800,
        schedulingOptions);

    Require(result.IsComplete, "Schedule incomplete.");
    Require(result.Days.Count == 1, "Expected one day.");

    var planned = result.Days[0].Stops[0];

    Require(
        planned.PlannedArrivalUtc ==
        new DateTimeOffset(
            2026, 12, 1, 3, 0, 0, TimeSpan.Zero),
        "Incorrect UTC arrival.");

    Require(
        planned.PlannedDepartureUtc ==
        new DateTimeOffset(
            2026, 12, 1, 4, 0, 0, TimeSpan.Zero),
        "Incorrect UTC departure.");

    Require(
        result.DestinationArrivalUtc ==
        new DateTimeOffset(
            2026, 12, 1, 4, 30, 0, TimeSpan.Zero),
        "Incorrect destination arrival.");
});

// TEST 22
Run("Unknown opening hours produce warnings", () =>
{
    var result = ItineraryScheduler.Generate(
        testDate, testDate,
        new[] { NewStop() },
        0,
        schedulingOptions);

    Require(result.IsComplete, "Schedule incomplete.");

    Require(
        result.Warnings.Any(w =>
            w.Contains("Opening hours are unverified")),
        "Opening-hours warning missing.");

    Require(
        result.Days[0].Warnings.Any(w =>
            w.Contains("Opening hours are unverified")),
        "Day-level warning missing.");

    Require(
        result.Days[0].Stops[0].Warnings.Any(w =>
            w.Contains("Opening hours are unverified")),
        "Stop-level warning missing.");
});

// TEST 23
Run("Fifteen-minute break does not inflate visit duration", () =>
{
    var result = ItineraryScheduler.Generate(
        testDate, testDate,
        new[]
        {
            NewStop(120, 0),
            NewStop(30, 0)
        },
        0,
        schedulingOptions);

    Require(result.IsComplete, "Schedule incomplete.");

    var first = result.Days[0].Stops[0];
    var second = result.Days[0].Stops[1];

    Require(
        first.PlannedDepartureUtc -
        first.PlannedArrivalUtc ==
        TimeSpan.FromMinutes(120),
        "Visit duration incorrectly includes break.");

    Require(
        second.PlannedArrivalUtc -
        first.PlannedDepartureUtc ==
        TimeSpan.FromMinutes(15),
        "Required activity break missing.");
});

// TEST 24
Run("Daily schedule accepts exact closing boundary", () =>
{
    var result = ItineraryScheduler.Generate(
        testDate, testDate,
        new[] { NewStop(600, 0) },
        0,
        schedulingOptions);

    Require(result.IsComplete, "Boundary rejected.");

    Require(
        result.DestinationArrivalUtc ==
        new DateTimeOffset(
            2026, 12, 1, 12, 30, 0, TimeSpan.Zero),
        "Destination must be reached at 18:00 SL time.");
});

// TEST 25
Run("Daily schedule rejects time overflow", () =>
{
    var result = ItineraryScheduler.Generate(
        testDate, testDate,
        new[] { NewStop(601, 0) },
        0,
        schedulingOptions);

    Require(
        !result.IsComplete,
        "Overflow schedule was accepted.");
});

// TEST 26
Run("Missing road travel duration rejected", () =>
{
    var result = ItineraryScheduler.Generate(
        testDate, testDate,
        new[] { NewStop(60, null) },
        0,
        schedulingOptions);

    Require(
        !result.IsComplete,
        "Unknown route duration accepted.");
});

// TEST 27
Run("Missing destination duration rejected", () =>
{
    var result = ItineraryScheduler.Generate(
        testDate, testDate,
        new[] { NewStop() },
        null,
        schedulingOptions);

    Require(
        !result.IsComplete,
        "Unknown destination duration accepted.");
});

// TEST 28
Run("Actual scheduler rejects eight-day trips", () =>
{
    Reject<ValidationException>(() =>
        ItineraryScheduler.Generate(
            testDate,
            testDate.AddDays(7),
            new[] { NewStop() },
            0,
            schedulingOptions));
});

// TEST 29
Run("Duplicate attractions rejected by scheduler", () =>
{
    var stop = NewStop();

    Reject<ValidationException>(() =>
        ItineraryScheduler.Generate(
            testDate, testDate,
            new[] { stop, stop },
            0,
            schedulingOptions));
});

// TEST 30
Run("Unapproved overnight routing rejected", () =>
{
    var result = ItineraryScheduler.Generate(
        testDate,
        testDate.AddDays(1),
        new[]
        {
            NewStop(300, 0),
            NewStop(300, 0)
        },
        0,
        schedulingOptions);

    Require(
        !result.IsComplete,
        "Unapproved overnight plan accepted.");
});

// TEST 31
Run("Disabled routing returns no fabricated route values", () =>
{
    var routing = new UnavailableTripRoutingService();

    var result = routing.ComputeAsync(
        new PublicRouteWaypoint(7, 80),
        new PublicRouteWaypoint(8, 81),
        new[]
        {
            new PublicRouteWaypoint(7, 81)
        },
        "DRIVE")
        .GetAwaiter().GetResult();

    Require(
        result.RouteStatus == "Unavailable",
        "Unexpected route availability.");

    Require(
        result.DistanceMeters is null &&
        result.DurationSeconds is null &&
        result.EncodedPolyline is null,
        "Fabricated route values returned.");

    Require(
        result.LegResults.Count == 2,
        "Unexpected route leg count.");

    Require(
        result.LegResults.All(leg =>
            leg.Status == "Unavailable" &&
            leg.DistanceMeters is null &&
            leg.DurationSeconds is null),
        "Unavailable legs contain fabricated values.");

    Require(
        result.Warnings.Count > 0,
        "Routing limitation warning missing.");
});

// TEST 32
Run("Routing rejects unapproved travel mode", () =>
{
    var routing = new UnavailableTripRoutingService();

    Reject<ValidationException>(() =>
        routing.ComputeAsync(
            new PublicRouteWaypoint(7, 80),
            new PublicRouteWaypoint(8, 81),
            Array.Empty<PublicRouteWaypoint>(),
            "WALK")
            .GetAwaiter().GetResult());
});


Console.WriteLine();
Console.WriteLine("===== FINAL SUMMARY =====");
Console.WriteLine($"Total  : {passed + failed}");
Console.WriteLine($"Passed : {passed}");
Console.WriteLine($"Failed : {failed}");
Console.WriteLine("Database writes: NONE");
Console.WriteLine("External API calls: NONE");

return failed == 0 ? 0 : 1;

sealed class TestEnvironment : IHostEnvironment
{
    public string EnvironmentName { get; set; } =
        Environments.Development;

    public string ApplicationName { get; set; } =
        "SoloMate.ComponentTests";

    public string ContentRootPath { get; set; } =
        Directory.GetCurrentDirectory();

    public IFileProvider ContentRootFileProvider { get; set; } =
        new NullFileProvider();
}
