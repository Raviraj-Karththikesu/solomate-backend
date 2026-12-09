using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.DTOs.TripPlanning;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Interfaces.Repositories;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Repositories;
using Solo_Mate_backend.Services.TripPlanning;

const string server = @"(localdb)\MSSQLLocalDB";
const string database = "SoloMate_TripPlanning_Release08_Test";
const string databaseGuid = "3151D8D4-9220-4552-89D3-7ED4DFC96157";
var sqlExecutionOptIn =
    Environment.GetEnvironmentVariable("SOLOMATE_SQL_TEST_EXECUTION_OPT_IN");

var sqlApprovalReference =
    Environment.GetEnvironmentVariable("SOLOMATE_SQL_TEST_APPROVAL_REFERENCE");

var sqlApprovedDatabase =
    Environment.GetEnvironmentVariable("SOLOMATE_SQL_TEST_APPROVED_DATABASE");

var sqlApprovedDatabaseGuid =
    Environment.GetEnvironmentVariable("SOLOMATE_SQL_TEST_APPROVED_DATABASE_GUID");

if (!string.Equals(
        sqlExecutionOptIn,
        "I_ACKNOWLEDGE_SQL_FIXTURE_WRITES",
        StringComparison.Ordinal)
    || string.IsNullOrWhiteSpace(sqlApprovalReference)
    || !string.Equals(sqlApprovedDatabase, database, StringComparison.Ordinal)
    || !string.Equals(sqlApprovedDatabaseGuid, databaseGuid, StringComparison.OrdinalIgnoreCase))
{
    Console.Error.WriteLine(
        "BLOCKED: Explicit Project Lead SQL execution approval and exact database identity are required.");

    Console.Error.WriteLine(
        "No database connection or fixture operation was started.");

    return 2;
}
const string connection = "Server=" + server + ";Database=" + database + ";Trusted_Connection=True;TrustServerCertificate=True";
var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
{
    ["TripPlanning:ApprovedDatabaseServer"] = server,
    ["TripPlanning:ApprovedDatabaseName"] = database,
    ["TripPlanning:ApprovedDatabaseGuid"] = databaseGuid,
    ["ConnectionStrings:SoloMate"] = connection
}).Build();
var services = new ServiceCollection();
services.AddDbContext<AppDbContext>(o => o.UseSqlServer(connection));
using var provider = services.BuildServiceProvider();
var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(connection).Options;
AppDbContext Open() => new(options);
int passed = 0, failed = 0;
bool seeded = false, cleaned = false;
var runId = Guid.NewGuid().ToString("N");
var district = Guid.NewGuid();
var attraction = Guid.NewGuid();
var location = Guid.NewGuid();
var dayId = Guid.NewGuid();
var stopId = Guid.NewGuid();
var activeRestriction = Guid.NewGuid();
var endedRestriction = Guid.NewGuid();
var today = DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromMinutes(330)).DateTime);
User NewUser(UserRole role, string suffix, bool active = true) => new()
{
    UserId = Guid.NewGuid(), FullName = "Trip SQL fixture " + suffix,
    Email = $"trip-{runId}-{suffix}@example.invalid", Role = role,
    IsActive = active, IsEmailVerified = true, CreatedAt = DateTime.UtcNow
};
var owner = NewUser(UserRole.Traveler, "owner");
var other = NewUser(UserRole.Traveler, "other");
var admin = NewUser(UserRole.SystemAdministrator, "admin");
var serviceProvider = NewUser(UserRole.ServiceProvider, "provider");
var restricted = NewUser(UserRole.Traveler, "restricted");
var historical = NewUser(UserRole.Traveler, "historical");
var inactive = NewUser(UserRole.Traveler, "inactive", false);
var users = new[] { owner, other, admin, serviceProvider, restricted, historical, inactive };
Trip NewTrip(User user, string status, int offset, bool deleted = false) => new()
{
    TripId = Guid.NewGuid(), UserId = user.UserId, DistrictId = district,
    Title = "SQL fixture " + runId, StartDate = today.AddDays(offset), EndDate = today.AddDays(offset),
    Status = status, TravelMode = "DRIVE", StartLocationSource = "manual", DestinationLocationSource = "manual",
    StartLocationId = location, DestinationLocationId = location,
    StartLatitude = 7m, StartLongitude = 80m, DestinationLatitude = 7m, DestinationLongitude = 80m,
    CreatedAtUtc = DateTimeOffset.UtcNow, IsDeleted = deleted,
    DeletedAtUtc = deleted ? DateTimeOffset.UtcNow : null
};
var first = NewTrip(owner, "Saved", 0);
var second = NewTrip(owner, "Saved", 1);
var third = NewTrip(owner, "Saved", 2);
var fourth = NewTrip(owner, "Saved", 3);
var past = NewTrip(owner, "Saved", -1);
var draft = NewTrip(owner, "Draft", 0);
var completed = NewTrip(owner, "Completed", 0);
var cancelled = NewTrip(owner, "Cancelled", 0);
var deleted = NewTrip(owner, "Saved", 0, true);
var foreign = NewTrip(other, "Saved", 0);
var adminTrip = NewTrip(admin, "Saved", 0);
var providerTrip = NewTrip(serviceProvider, "Saved", 0);
var restrictedTrip = NewTrip(restricted, "Saved", 0);
var historicalTrip = NewTrip(historical, "Saved", 0);
var inactiveTrip = NewTrip(inactive, "Saved", 0);
var trips = new[] { first, second, third, fourth, past, draft, completed, cancelled, deleted, foreign, adminTrip, providerTrip, restrictedTrip, historicalTrip, inactiveTrip };
static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
async Task Run(string name, Func<Task> test)
{
    try { await test(); passed++; Console.WriteLine("PASS: " + name); }
    catch (Exception ex) { failed++; Console.WriteLine("FAIL: " + name + " — " + ex.GetType().Name + ": " + ex.Message); }
}
// Exact database identity and migration chain, physical table/column inventory,
// enabled/trusted constraints, and exact baseline row counts. No schema changes.
async Task Preflight(bool requireEmpty)
{
    await TripPlanningRuntimeGuard.VerifyDatabaseAsync(provider, configuration);
    await using var db = Open();
    Require(!db.Database.HasPendingModelChanges(), "EF model differs from migration snapshot.");
    var expected = db.Model.GetRelationalModel().Tables.SelectMany(t => t.Columns.Select(c => (t.Schema ?? "dbo", t.Name, c.Name))).ToHashSet();
    await db.Database.OpenConnectionAsync();
    var conn = db.Database.GetDbConnection();
    var actual = new HashSet<(string, string, string)>();
    await using (var cmd = conn.CreateCommand())
    {
        cmd.CommandText = "SELECT SCHEMA_NAME(t.schema_id),t.name,c.name FROM sys.tables t JOIN sys.columns c ON c.object_id=t.object_id WHERE t.is_ms_shipped=0 AND NOT (SCHEMA_NAME(t.schema_id)='dbo' AND t.name='__EFMigrationsHistory')";
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync()) actual.Add((r.GetString(0),r.GetString(1),r.GetString(2)));
    }
    Require(expected.SetEquals(actual), "Physical table/column inventory differs from EF model.");
    var tables = actual.Select(c => (c.Item1,c.Item2)).Distinct().ToArray();
    Require(tables.Length == 55, "Expected exactly 55 application tables.");
    await using (var cmd = conn.CreateCommand())
    {
        cmd.CommandText = "SELECT (SELECT COUNT(*) FROM sys.foreign_keys WHERE is_disabled=1 OR is_not_trusted=1)+(SELECT COUNT(*) FROM sys.check_constraints WHERE is_disabled=1 OR is_not_trusted=1)+(SELECT COUNT(*) FROM sys.indexes WHERE is_disabled=1)";
        Require(Convert.ToInt32(await cmd.ExecuteScalarAsync()) == 0, "Disabled/untrusted database constraints or indexes.");
    }
    if (requireEmpty)
    {
        foreach (var (schema, table) in tables)
        {
            string Quote(string name) => "[" + name.Replace("]", "]]") + "]";
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = $"SELECT COUNT_BIG(*) FROM {Quote(schema)}.{Quote(table)}";
            Require(Convert.ToInt64(await cmd.ExecuteScalarAsync()) == 0, "Unexpected baseline rows in " + table);
        }
    }
    Console.WriteLine("PASS: database identity, migration chain, model/table/column inventory, constraint status" + (requireEmpty ? ", zero application records" : ""));
}
async Task Seed()
{
    await using var db = Open();
    await using var tx = await db.Database.BeginTransactionAsync();
    await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO dbo.Districts (DistrictId,Name,IsActive) VALUES ({district},{"Fixture " + runId},1)");
    await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO dbo.Locations (LocationId,DistrictId,Name,Latitude,Longitude,IsActive) VALUES ({location},{district},{"Synthetic location"},7,80,1)");
    await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO dbo.Attractions (AttractionId,DistrictId,Name,Latitude,Longitude,DefaultVisitMinutes,IsActive) VALUES ({attraction},{district},{"Synthetic attraction"},7,80,60,1)");
    db.Users.AddRange(users); await db.SaveChangesAsync();
    db.Trips.AddRange(trips); await db.SaveChangesAsync();
    var date = today.ToDateTime(TimeOnly.MinValue);
    var arrival = new DateTimeOffset(today.ToDateTime(new TimeOnly(8,0)), TimeSpan.FromMinutes(330)).ToUniversalTime();
    await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO dbo.ItineraryDays (DayId,TripId,DayNumber,LocalDate,PlannedStartLocal,IsActive) VALUES ({dayId},{first.TripId},1,{date},'08:00:00',1)");
    await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO dbo.TripStops (TripStopId,TripId,DayId,AttractionId,SortOrder,VisitMinutes,PlannedArrivalUtc,PlannedDepartureUtc,StopStatus) VALUES ({stopId},{first.TripId},{dayId},{attraction},1,60,{arrival},{arrival.AddHours(1)},'Pending')");
    var now = DateTimeOffset.UtcNow;
    await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO dbo.AccountRestrictions (RestrictionId,UserId,AdminUserId,Reason,CreatedAt) VALUES ({activeRestriction},{restricted.UserId},{admin.UserId},{"Synthetic active restriction"},{now})");
    await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO dbo.AccountRestrictions (RestrictionId,UserId,AdminUserId,Reason,CreatedAt,EndedAt,EndedByAdminUserId,EndReason) VALUES ({endedRestriction},{historical.UserId},{admin.UserId},{"Synthetic historical restriction"},{now.AddMinutes(-1)},{now},{admin.UserId},{"Synthetic ended restriction"})");
    await tx.CommitAsync(); seeded = true;
}
async Task Cleanup()
{
    await Preflight(false);
    await using var db = Open();
    await using var tx = await db.Database.BeginTransactionAsync();
    await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM dbo.TripStops WHERE TripStopId={stopId} AND TripId={first.TripId}");
    await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM dbo.ItineraryDays WHERE DayId={dayId} AND TripId={first.TripId}");
    foreach (var trip in trips) await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM dbo.Trips WHERE TripId={trip.TripId} AND UserId={trip.UserId} AND DistrictId={district}");
    await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM dbo.AccountRestrictions WHERE RestrictionId={activeRestriction} AND UserId={restricted.UserId}");
    await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM dbo.AccountRestrictions WHERE RestrictionId={endedRestriction} AND UserId={historical.UserId}");
    await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM dbo.Attractions WHERE AttractionId={attraction} AND DistrictId={district}");
    await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM dbo.Locations WHERE LocationId={location} AND DistrictId={district}");
    await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM dbo.Districts WHERE DistrictId={district}");
    foreach (var user in users) await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM dbo.Users WHERE UserId={user.UserId} AND Email={user.Email}");
    await tx.CommitAsync();
    await Preflight(true); cleaned = true;
}
async Task<TripDetailsDto?> Detail(Trip t, User u) { await using var db = Open(); return await new TripRepository(db).GetByIdAsync(t.TripId,u.UserId); }
async Task<IReadOnlyList<UpcomingTripSummaryDto>> Upcoming(User u) { await using var db = Open(); return await new TripRepository(db).GetUpcomingTripsAsync(u.UserId,today); }
async Task<Trip> Actual(Trip t) { await using var db = Open(); return await db.Trips.AsNoTracking().SingleAsync(x => x.TripId == t.TripId); }
async Task<TripWriteResult> Life(Trip t, User u, TripLifecycleOperation op, byte[] version)
{
    await using var db = Open();
    return await new TripLifecycleRepository(db,TripPlanningApprovedPolicies.CreateLifecyclePolicy()).ExecuteAsync(u.UserId,t.TripId,op,version);
}
try
{
    Console.WriteLine("Fixture run ID: " + runId);
    await Preflight(true);
    await Seed();
    await Run("Owner retrieves saved trip", async () => Require((await Detail(first,owner))?.TripId == first.TripId,"Owner retrieval failed"));
    await Run("Cross-user detail denied", async () => Require(await Detail(first,other) is null,"Foreign trip disclosed"));
    await Run("Deleted trip hidden", async () => Require(await Detail(deleted,owner) is null,"Deleted trip disclosed"));
    await Run("Administrator repository access denied", async () => Require(await Detail(adminTrip,admin) is null && (await Upcoming(admin)).Count==0,"Admin accessed traveler trip"));
    await Run("Service provider repository access denied", async () => Require(await Detail(providerTrip,serviceProvider) is null && (await Upcoming(serviceProvider)).Count==0,"Provider accessed traveler trip"));
    await Run("Inactive traveler denied", async () => Require(await Detail(inactiveTrip,inactive) is null && (await Upcoming(inactive)).Count==0,"Inactive traveler accessed trip"));
    await Run("Active restriction denies reads", async () => Require(await Detail(restrictedTrip,restricted) is null && (await Upcoming(restricted)).Count==0,"Active restriction ignored"));
    await Run("Historical restriction allows reads", async () => Require((await Detail(historicalTrip,historical))?.TripId==historicalTrip.TripId && (await Upcoming(historical)).Count==1,"Historical restriction blocked permitted read"));
    await Run("All upcoming saved, current/future, owned, ordered", async () => Require((await Upcoming(owner)).Select(x=>x.TripId).SequenceEqual(new[]{first.TripId,second.TripId,third.TripId,fourth.TripId}),"Unexpected upcoming trip IDs/order"));
    await Run("Start without itinerary rejected", async () => Require((await Life(second,owner,TripLifecycleOperation.Start,(await Actual(second)).RowVersion)).Outcome==TripWriteOutcome.InvalidState && (await Actual(second)).Status=="Saved","Invalid start changed trip"));
    await Run("Cross-user lifecycle denied", async () => Require((await Life(first,other,TripLifecycleOperation.Start,(await Actual(first)).RowVersion)).Outcome==TripWriteOutcome.NotFound,"Foreign lifecycle permitted"));
    await Run("Active restriction denies lifecycle", async () => Require((await Life(restrictedTrip,restricted,TripLifecycleOperation.Start,(await Actual(restrictedTrip)).RowVersion)).Outcome==TripWriteOutcome.NotFound,"Restricted lifecycle permitted"));
    await Run("Cancellation fails closed and preserves version", async () => { var before=await Actual(second); var result=await Life(second,owner,TripLifecycleOperation.Cancel,before.RowVersion); var after=await Actual(second); Require(result.Outcome==TripWriteOutcome.InvalidState && after.Status==before.Status && after.RowVersion.SequenceEqual(before.RowVersion),"Cancellation changed trip"); });
    await Run("Soft deletion fails closed and preserves version", async () => { var before=await Actual(draft); var result=await Life(draft,owner,TripLifecycleOperation.Delete,before.RowVersion); var after=await Actual(draft); Require(result.Outcome==TripWriteOutcome.InvalidState && !after.IsDeleted && after.RowVersion.SequenceEqual(before.RowVersion),"Deletion changed trip"); });
    await Run("Start, stale-version rejection, completion", async () => { var before=await Actual(first); var started=await Life(first,owner,TripLifecycleOperation.Start,before.RowVersion); Require(started.Outcome==TripWriteOutcome.Success && started.RowVersion?.Length==8,"Start failed"); var after=await Actual(first); Require(after.Status=="InProgress" && !after.RowVersion.SequenceEqual(before.RowVersion),"Start not persisted"); Require((await Life(first,owner,TripLifecycleOperation.Complete,before.RowVersion)).Outcome==TripWriteOutcome.ConcurrencyConflict,"Stale version accepted"); Require((await Actual(first)).Status=="InProgress","Stale request changed trip"); Require((await Life(first,owner,TripLifecycleOperation.Complete,after.RowVersion)).Outcome==TripWriteOutcome.Success && (await Actual(first)).Status=="Completed","Completion failed"); });
}
catch (Exception ex) { failed++; Console.WriteLine("FAIL: setup/preflight — " + ex.GetType().Name + ": " + ex.Message); }
finally
{
    if (seeded)
    {
        try { await Cleanup(); }
        catch (Exception ex) { failed++; Console.WriteLine("FAIL: cleanup — " + ex.Message + "; fixture run ID: " + runId); }
    }
    else Console.WriteLine("Fixture cleanup not executed: seed did not report a successful commit.");
}
Console.WriteLine($"SQL scenarios passed: {passed}; failures (including setup/cleanup): {failed}");
Console.WriteLine("Fixture cleanup: " + (cleaned ? "PASS — zero application records" : "NOT VERIFIED"));
Console.WriteLine("HTTP testing: NOT EXECUTED; TripWriteRepository creation/update: NOT EXECUTED; external calls: NONE");
return failed == 0 && cleaned ? 0 : 1;
