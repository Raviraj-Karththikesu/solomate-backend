using System.Reflection;
using Solo_Mate_backend.DTOs.TripPlanning;
using Solo_Mate_backend.Interfaces.Services;
using Solo_Mate_backend.Services.TripPlanning;

var passed = 0;
var failed = 0;

void Run(string name, Func<Task> test)
{
    try
    {
        test().GetAwaiter().GetResult();
        passed++;
        Console.WriteLine($"PASS: {name}");
    }
    catch (Exception ex)
    {
        failed++;
        Console.WriteLine($"FAIL: {name}: {ex}");
    }
}

void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var userId = Guid.NewGuid();
var firstId = Guid.NewGuid();
var secondId = Guid.NewGuid();

var summaries = new List<UpcomingTripSummaryDto>
{
    new()
    {
        TripId = firstId,
        Title = "Jaffna Weekend",
        DistrictId = Guid.NewGuid(),
        DistrictName = "Jaffna",
        StartDate = new DateOnly(2026, 12, 5),
        EndDate = new DateOnly(2026, 12, 7),
        Status = "Saved"
    },
    new()
    {
        TripId = secondId,
        Title = "Kandy Journey",
        DistrictId = Guid.NewGuid(),
        DistrictName = "Kandy",
        StartDate = new DateOnly(2026, 12, 12),
        EndDate = new DateOnly(2026, 12, 14),
        Status = "Saved"
    }
};

var proxy = DispatchProxy.Create<ITripService, TripServiceProxy>();
var handler = (TripServiceProxy)(object)proxy;
handler.Result = summaries;

var adapter = new HomeUpcomingTripsSourceAdapter(proxy);

Run("Maps all Home contract fields without leaking Trip Planning-only fields", async () =>
{
    var result = await adapter.GetUpcomingTripsAsync(userId);
    if (result is null || result.Count != 2) { throw new Exception("Expected two mapped trips."); }
    Require(result[0].TripId == firstId, "First TripId mismatch.");
    Require(result[0].TripName == "Jaffna Weekend", "Title was not mapped to TripName.");
    Require(result[0].StartDate == new DateOnly(2026, 12, 5), "StartDate mismatch.");
    Require(result[0].EndDate == new DateOnly(2026, 12, 7), "EndDate mismatch.");
    Require(result[1].TripName == "Kandy Journey", "Second title mismatch.");
});

Run("Passes authenticated owner identifier through to Trip service", async () =>
{
    _ = await adapter.GetUpcomingTripsAsync(userId);
    Require(handler.LastUserId == userId, "Owner user ID was not forwarded.");
});

Run("Returns an empty collection when no eligible upcoming trips exist", async () =>
{
    handler.Result = Array.Empty<UpcomingTripSummaryDto>();
    var result = await adapter.GetUpcomingTripsAsync(userId);
    Require(result is not null && result.Count == 0, "Expected a non-null empty collection.");
});

Run("Propagates service failures instead of converting them to an empty collection", async () =>
{
    handler.Failure = new InvalidOperationException("synthetic authorization/database failure");
    try
    {
        _ = await adapter.GetUpcomingTripsAsync(userId);
        throw new InvalidOperationException("Expected service exception was swallowed.");
    }
    catch (InvalidOperationException ex) when (
        ex.Message == "synthetic authorization/database failure")
    {
        // Expected: failures are propagated unchanged.
    }
});

Run("Propagates cancellation", async () =>
{
    handler.Failure = null;
    using var cts = new CancellationTokenSource();
    cts.Cancel();
    handler.Failure = new OperationCanceledException(cts.Token);

    try
    {
        _ = await adapter.GetUpcomingTripsAsync(userId, cts.Token);
        throw new InvalidOperationException("Expected cancellation was swallowed.");
    }
    catch (OperationCanceledException)
    {
        // Expected.
    }
});

handler.Failure = null;
Console.WriteLine($"HOME ADAPTER TESTS: {passed} passed; {failed} failed");
if (failed != 0) Environment.ExitCode = 1;

public class TripServiceProxy : DispatchProxy
{
    public IReadOnlyList<UpcomingTripSummaryDto> Result { get; set; }
        = Array.Empty<UpcomingTripSummaryDto>();
    public Exception? Failure { get; set; }
    public Guid LastUserId { get; private set; }

    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
    {
        if (targetMethod?.Name != nameof(ITripService.GetUpcomingTripsAsync))
            throw new NotSupportedException($"Unexpected method: {targetMethod?.Name}");

        LastUserId = (Guid)(args![0] ?? Guid.Empty);
        var token = (CancellationToken)(args[1] ?? CancellationToken.None);

        if (Failure is not null)
            return Task.FromException<IReadOnlyList<UpcomingTripSummaryDto>>(Failure);

        token.ThrowIfCancellationRequested();
        return Task.FromResult(Result);
    }
}
