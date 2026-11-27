using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.DTOs.TripPlanning;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Interfaces.Repositories;
using Solo_Mate_backend.Interfaces.Services;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Repositories;
using Solo_Mate_backend.Services.TripPlanning;

// Test-only executable. Never register the synthetic router in Program.cs.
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
var policy = TripPlanningApprovedPolicies.CreateWritePolicy();
services.AddTripPlanningModule(policy, TripPlanningApprovedPolicies.CreateLifecyclePolicy(), TripPlanningApprovedPolicies.CreateSchedulingOptions());
services.AddScoped<IRoutingService, SyntheticRouting>();
using var provider = services.BuildServiceProvider();
AppDbContext Open(SaveChangesInterceptor? interceptor = null)
{
    var b = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(connection);
    if (interceptor is not null) b.AddInterceptors(interceptor);
    return new AppDbContext(b.Options);
}
int passed = 0, failed = 0;
bool preflightPassed = false, cleaned = false;
var runId = Guid.NewGuid().ToString("N");
var prefix = "TripWrite fixture " + runId;
var district = Guid.NewGuid();
var interests = new[] { Guid.NewGuid(), Guid.NewGuid() };
var attractions = new[] { Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid() };
var locations = new[] { Guid.NewGuid(), Guid.NewGuid() };
var activeRestriction = Guid.NewGuid();
var endedRestriction = Guid.NewGuid();
var date = DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromMinutes(330)).DateTime).AddDays(1);
User NewUser(UserRole role, string suffix, bool active = true) => new()
{
    UserId = Guid.NewGuid(), FullName = prefix + " " + suffix,
    Email = $"tripwrite-{runId}-{suffix}@example.invalid", Role = role,
    IsActive = active, IsEmailVerified = true, CreatedAt = DateTime.UtcNow
};
var owner = NewUser(UserRole.Traveler,"owner");
var other = NewUser(UserRole.Traveler,"other");
var admin = NewUser(UserRole.SystemAdministrator,"admin");
var serviceProvider = NewUser(UserRole.ServiceProvider,"provider");
var restricted = NewUser(UserRole.Traveler,"restricted");
var historical = NewUser(UserRole.Traveler,"historical");
var inactive = NewUser(UserRole.Traveler,"inactive",false);
var users = new[] {owner, other, admin, serviceProvider, restricted, historical, inactive};
var userIds = users.Select(x => x.UserId).ToArray();
static void Require(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
async Task Run(string name, Func<Task> test)
{
    try { await test(); passed++; Console.WriteLine("PASS: " + name); }
    catch (Exception ex) { failed++; Console.WriteLine("FAIL: " + name + " — " + ex.GetType().Name + ": " + ex.Message); }
}
async Task Reject<T>(Func<Task> action) where T:Exception
{
    try { await action(); } catch (T) { return; }
    throw new InvalidOperationException("Expected " + typeof(T).Name);
}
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
    await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO dbo.Districts (DistrictId,Name,IsActive) VALUES ({district},{prefix},1)");
    for (int i=0;i<locations.Length;i++)
        await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO dbo.Locations (LocationId,DistrictId,Name,Latitude,Longitude,IsActive) VALUES ({locations[i]},{district},{prefix+" location "+i},{7m+i*0.01m},80,1)");
    for (int i=0;i<attractions.Length;i++)
        await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO dbo.Attractions (AttractionId,DistrictId,Name,Latitude,Longitude,DefaultVisitMinutes,IsActive) VALUES ({attractions[i]},{district},{prefix+" attraction "+i},{7.1m+i*0.01m},80,60,1)");
    for (int i=0;i<interests.Length;i++)
        await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO dbo.Interests (InterestId,Name,IsActive) VALUES ({interests[i]},{prefix+" interest "+i},1)");
    db.Users.AddRange(users); await db.SaveChangesAsync();
    var now = DateTimeOffset.UtcNow;
    await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO dbo.AccountRestrictions (RestrictionId,UserId,AdminUserId,Reason,CreatedAt) VALUES ({activeRestriction},{restricted.UserId},{admin.UserId},{prefix},{now})");
    await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO dbo.AccountRestrictions (RestrictionId,UserId,AdminUserId,Reason,CreatedAt,EndedAt,EndedByAdminUserId,EndReason) VALUES ({endedRestriction},{historical.UserId},{admin.UserId},{prefix},{now.AddMinutes(-1)},{now},{admin.UserId},{prefix})");
    await tx.CommitAsync();
}
async Task Cleanup()
{
    await Preflight(false);
    await using var db = Open();
    await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
    // Repository-generated trip IDs are discovered only within this run's known owner/district/title set.
    var ids = await db.Trips.AsNoTracking().Where(t=>userIds.Contains(t.UserId) && t.DistrictId==district && t.Title.StartsWith(prefix)).Select(t=>t.TripId).ToArrayAsync();
    foreach(var id in ids)
    {
        await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM dbo.TripStops WHERE TripId={id}");
        await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM dbo.ActivitySelections WHERE TripId={id}");
        await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM dbo.ItineraryDays WHERE TripId={id}");
        await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM dbo.Trips WHERE TripId={id} AND DistrictId={district}");
    }
    await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM dbo.AccountRestrictions WHERE RestrictionId={activeRestriction} AND UserId={restricted.UserId}");
    await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM dbo.AccountRestrictions WHERE RestrictionId={endedRestriction} AND UserId={historical.UserId}");
    foreach(var id in attractions) await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM dbo.Attractions WHERE AttractionId={id} AND DistrictId={district}");
    foreach(var id in locations) await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM dbo.Locations WHERE LocationId={id} AND DistrictId={district}");
    foreach(var id in interests) await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM dbo.Interests WHERE InterestId={id}");
    await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM dbo.Districts WHERE DistrictId={district}");
    foreach(var u in users) await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM dbo.Users WHERE UserId={u.UserId} AND Email={u.Email}");
    await tx.CommitAsync();
    await Preflight(true); cleaned=true;
}
TripSaveStopDto[] Stops(params Guid[] ids) => ids.Select((id,i)=>new TripSaveStopDto {AttractionId=id, DayNumber=1,SortOrder=i+1,VisitMinutes=60,Notes="Synthetic fixture"}).ToArray();
LocationInputDto Origin() => new() {Source="manual",Latitude=7,Longitude=80};
LocationInputDto Destination() => new() {Source="manual",Latitude=7.01,Longitude=80};
CreateTripRequest Request(string suffix, params Guid[] ids) => new()
{
    Title=prefix+" "+suffix, DistrictId=district, StartPoint=Origin(),Destination=Destination(),StartDate=date,EndDate=date,
    TravelMode="DRIVE",Stops=Stops(ids),InterestIds=new[]{interests[0]}
};
UpdateTripRequest Update(string suffix, byte[] version, params Guid[] ids) => new()
{
    Title=prefix+" "+suffix,DistrictId=district,StartPoint=Origin(),Destination=Destination(),StartDate=date,EndDate=date,
    TravelMode="DRIVE",Stops=Stops(ids),InterestIds=new[]{interests[1]},RowVersion=version
};
async Task<TripWriteResult> Create(User user, CreateTripRequest request)
{
    await using var scope=provider.CreateAsyncScope();
    return await scope.ServiceProvider.GetRequiredService<ITripService>().CreateTripAsync(user.UserId,request);
}
async Task<TripWriteResult> Save(User user, Guid id, UpdateTripRequest request)
{
    await using var scope=provider.CreateAsyncScope();
    return await scope.ServiceProvider.GetRequiredService<ITripService>().UpdateTripAsync(user.UserId,id,request);
}
async Task<Guid> CreateFixture(string suffix, User? user=null)
{
    var r=await Create(user??owner,Request(suffix,attractions[0],attractions[1]));
    Require(r.Outcome==TripWriteOutcome.Success && r.TripId.HasValue && r.RowVersion?.Length==8,"Create failed");
    return r.TripId!.Value;
}
async Task<Trip> Actual(Guid id) { await using var db=Open(); return await db.Trips.AsNoTracking().SingleAsync(x=>x.TripId==id); }
async Task<TripDetailsDto> Detail(Guid id)
{
    await using var db=Open();
    return await new TripRepository(db).GetByIdAsync(id,owner.UserId) ?? throw new InvalidOperationException("Trip details missing");
}
async Task<TripStop[]> ActualStops(Guid id) { await using var db=Open(); return await db.TripStops.AsNoTracking().Where(x=>x.TripId==id).OrderBy(x=>x.SortOrder).ToArrayAsync(); }
async Task<string> Snapshot(Guid id)
{
    await using var db=Open();
    var trip=await db.Trips.AsNoTracking().SingleAsync(t=>t.TripId==id);
    var days=await db.ItineraryDays.AsNoTracking().Where(t=>t.TripId==id).OrderBy(t=>t.DayId).ToArrayAsync();
    var stops=await db.TripStops.AsNoTracking().Where(t=>t.TripId==id).OrderBy(t=>t.TripStopId).ToArrayAsync();
    var selected=await db.ActivitySelections.AsNoTracking().Where(t=>t.TripId==id).OrderBy(t=>t.SelectionId).ToArrayAsync();
    return JsonSerializer.Serialize(new {trip,days,stops,selected});
}
async Task<int> CountTrips() { await using var db=Open(); return await db.Trips.CountAsync(); }
async Task<(TripWritePlan Plan, IReadOnlyList<TripWriteDaySchedule> Days)> Plan(TripWriteRequest request)
{
    await using var scope=provider.CreateAsyncScope();
    var plan=await scope.ServiceProvider.GetRequiredService<TripWritePlanFactory>().BuildAsync(request);
    var days=await scope.ServiceProvider.GetRequiredService<TripWriteSchedulingService>().BuildAsync(plan);
    return (plan,days);
}
try
{
    Console.WriteLine("Batch B fixture run ID: "+runId);
    await Preflight(true); preflightPassed=true;
    await Seed();
    await Run("Service creation persists parent, children, interests and warning",async()=>
    {
        var result=await Create(owner,Request("create",attractions[0],attractions[1]));
        Require(result.Outcome==TripWriteOutcome.Success && result.TripId.HasValue && result.RowVersion?.Length==8,"Create result invalid");
        Require(result.Warnings.Any(w=>w.Contains("Opening hours are unverified")),"Create warning missing");
        var id=result.TripId!.Value; var t=await Actual(id); var detail=await Detail(id);
        Require(t.Status=="Saved" && t.UserId==owner.UserId && t.DistrictId==district && t.RowVersion.SequenceEqual(result.RowVersion!),"Parent persistence invalid");
        Require(detail.Days.Count()==1 && detail.Days[0].Stops.Select(x=>x.AttractionId).SequenceEqual(attractions.Take(2)),"Child persistence invalid");
        Require(detail.InterestIds.SequenceEqual(new[]{interests[0]}),"Interest persistence invalid");
        var actual=await ActualStops(id);
        Require(actual.All(x=>x.StopStatus=="Pending" && x.PlannedArrivalUtc.HasValue && x.PlannedDepartureUtc.HasValue),"Stop timings/status invalid");
    });
    await Run("Service update replaces stop, preserves retained ID, version and warnings",async()=>
    {
        var id=await CreateFixture("update-initial"); var before=await Actual(id); var stops=await ActualStops(id);
        var result=await Save(owner,id,Update("update-replaced",before.RowVersion,attractions[1],attractions[2]));
        Require(result.Outcome==TripWriteOutcome.Success && result.Warnings.Any(w=>w.Contains("Opening hours are unverified")),"Update or warning failed");
        var after=await Actual(id); var revised=await ActualStops(id);
        Require(after.Title==prefix+" update-replaced" && !after.RowVersion.SequenceEqual(before.RowVersion),"Parent not updated");
        Require(revised.Length==2 && revised[0].TripStopId==stops[1].TripStopId && revised[0].DayId==stops[1].DayId && revised[1].AttractionId==attractions[2] && revised.All(x=>x.AttractionId!=attractions[0]),"Replacement identity/order invalid");
        Require((await Detail(id)).InterestIds.SequenceEqual(new[]{interests[1]}),"Interest replacement invalid");
    });
    await Run("Stop planner removal persists while retaining surviving ID",async()=>
    {
        var id=await CreateFixture("remove"); var before=await Detail(id); var stops=await ActualStops(id);
        var request=new TripStopEditPlanner().RemoveStop(before,new RemoveTripStopRequest{TripStopId=stops[0].TripStopId,RowVersion=before.RowVersion});
        Require((await Save(owner,id,request)).Outcome==TripWriteOutcome.Success,"Stop removal failed");
        var after=await ActualStops(id);
        Require(after.Length==1 && after[0].TripStopId==stops[1].TripStopId && after[0].SortOrder==1,"Wrong stop removed or identity lost");
    });
    await Run("Stop planner reordering persists both identities",async()=>
    {
        var id=await CreateFixture("reorder"); var detail=await Detail(id); var stops=await ActualStops(id);
        var request=new TripStopEditPlanner().ReorderStops(detail,new ReorderTripStopsRequest{DayNumber=1,OrderedTripStopIds=new[]{stops[1].TripStopId,stops[0].TripStopId},RowVersion=detail.RowVersion});
        Require((await Save(owner,id,request)).Outcome==TripWriteOutcome.Success,"Reorder failed");
        var after=await ActualStops(id);
        Require(after.Select(x=>x.TripStopId).SequenceEqual(new[]{stops[1].TripStopId,stops[0].TripStopId}),"Order or identity changed incorrectly");
    });
    await Run("Repository stale RowVersion rejected without any mutation",async()=>
    {
        var id=await CreateFixture("stale"); var v=(await Actual(id)).RowVersion;
        Require((await Save(owner,id,Update("stale-first",v,attractions[1],attractions[0]))).Outcome==TripWriteOutcome.Success,"First update failed");
        var baseline=await Snapshot(id); var p=await Plan(Update("stale-rejected",v,attractions[2]));
        await using var db=Open();
        Require((await new TripWriteRepository(db,policy).UpdateAsync(owner.UserId,id,p.Plan,p.Days)).Outcome==TripWriteOutcome.ConcurrencyConflict,"Stale write accepted");
        Require(await Snapshot(id)==baseline,"Stale write changed state");
    });
    await Run("Repository foreign owner update denied",async()=>
    {
        var id=await CreateFixture("foreign"); var baseline=await Snapshot(id); var p=await Plan(Update("unauthorized",(await Actual(id)).RowVersion,attractions[2]));
        await using var db=Open();
        Require((await new TripWriteRepository(db,policy).UpdateAsync(other.UserId,id,p.Plan,p.Days)).Outcome==TripWriteOutcome.NotFound,"Foreign write accepted");
        Require(await Snapshot(id)==baseline,"Foreign write changed state");
    });
    await Run("Repository denies admin, provider, inactive and actively restricted creation",async()=>
    {
        var count=await CountTrips(); var p=await Plan(Request("denied",attractions[0]));
        foreach(var u in new[]{admin,serviceProvider,inactive,restricted})
        {
            await using var db=Open();
            Require((await new TripWriteRepository(db,policy).CreateAsync(u.UserId,p.Plan,p.Days)).Outcome==TripWriteOutcome.NotFound,"Unauthorized create accepted: "+u.Role);
        }
        Require(await CountTrips()==count,"Denied create persisted a trip");
    });
    await Run("Historical restriction permits eligible traveler creation",async()=>
    {
        var id=await CreateFixture("historical",historical);
        Require((await Actual(id)).UserId==historical.UserId,"Wrong owner");
    });
    await Run("InProgress trip write rejected without changes",async()=>
    {
        var id=await CreateFixture("inprogress"); var before=await Actual(id);
        await using(var db=Open()) Require((await new TripLifecycleRepository(db,TripPlanningApprovedPolicies.CreateLifecyclePolicy()).ExecuteAsync(owner.UserId,id,TripLifecycleOperation.Start,before.RowVersion)).Outcome==TripWriteOutcome.Success,"Start failed");
        var snapshot=await Snapshot(id); var p=await Plan(Update("invalid-state",(await Actual(id)).RowVersion,attractions[2]));
        await using(var db=Open()) Require((await new TripWriteRepository(db,policy).UpdateAsync(owner.UserId,id,p.Plan,p.Days)).Outcome==TripWriteOutcome.InvalidState,"InProgress update accepted");
        Require(await Snapshot(id)==snapshot,"Rejected update changed state");
    });
    await Run("Creation rolls back after parent SaveChanges on injected child failure",async()=>
    {
        var count=await CountTrips(); var p=await Plan(Request("rollback-create",attractions[0])); var fault=new FailSecondSave();
        await using(var db=Open(fault)) await Reject<InjectedFailure>(async()=>{await new TripWriteRepository(db,policy).CreateAsync(owner.UserId,p.Plan,p.Days);});
        Require(fault.Calls==2 && await CountTrips()==count,"Parent write survived rollback or fault not reached");
        await using var check=Open();
        Require(!await check.Trips.AnyAsync(t=>t.Title==prefix+" rollback-create"),"Rollback trip exists");
    });
    await Run("Update rollback preserves parent, RowVersion and itinerary",async()=>
    {
        var id=await CreateFixture("rollback-update-before"); var original=await Snapshot(id);
        var p=await Plan(Update("rollback-update-after",(await Actual(id)).RowVersion,attractions[2])); var fault=new FailSecondSave();
        await using(var db=Open(fault)) await Reject<InjectedFailure>(async()=>{await new TripWriteRepository(db,policy).UpdateAsync(owner.UserId,id,p.Plan,p.Days);});
        Require(fault.Calls==2 && await Snapshot(id)==original,"Update rollback did not preserve state");
    });
    await Run("Disabled production router refuses schedule without writes",async()=>
    {
        var count=await CountTrips(); var p=await Plan(Request("live-disabled",attractions[0]));
        await using var scope=provider.CreateAsyncScope(); var sp=scope.ServiceProvider;
        var scheduler=new TripWriteSchedulingService(sp.GetRequiredService<IAttractionRepository>(),sp.GetRequiredService<IPublicRouteLocationRepository>(),new UnavailableTripRoutingService(),TripPlanningApprovedPolicies.CreateSchedulingOptions(),policy);
        await Reject<TripScheduleUnavailableException>(async()=>{await scheduler.BuildAsync(p.Plan);});
        Require(await CountTrips()==count,"Blocked route changed database");
    });
    await Run("Two independent SQL sessions available for simultaneous EF contexts", async () =>
    {
        await using var left = Open();
        await using var right = Open();
        await Task.WhenAll(left.Database.OpenConnectionAsync(), right.Database.OpenConnectionAsync());
        async Task<int> Spid(AppDbContext db)
        {
            await using var cmd = db.Database.GetDbConnection().CreateCommand();
            cmd.CommandText = "SELECT @@SPID;";
            return Convert.ToInt32(await cmd.ExecuteScalarAsync());
        }
        var a = await Spid(left);
        var b = await Spid(right);
        Require(a > 0 && b > 0 && a != b, "Independent EF contexts reused the same physical SQL session.");
    });
    await Run("Concurrent same-trip RowVersion updates enforce one winner and preserve children", async () =>
    {
        var id = await CreateFixture("concurrency-same-before");
        var original = await Actual(id);
        var originalSnapshot = await Snapshot(id);
        Require(original.RowVersion.Length == 8, "Missing RowVersion before concurrent test.");
        using var ready = new CountdownEvent(2);
        using var start = new ManualResetEventSlim(false);
        Task<TripWriteResult> Launch(string title, Guid[] newStops) => Task.Run(async () =>
        {
            ready.Signal();
            if (!start.Wait(TimeSpan.FromSeconds(15)))
                throw new TimeoutException("Concurrent start gate timed out.");
            // Save creates a new service scope, EF DbContext and DB connection per request.
            return await Save(owner, id, Update(title, original.RowVersion, newStops));
        });
        var t1 = Launch("concurrency-left", new[] { attractions[0], attractions[2] });
        var t2 = Launch("concurrency-right", new[] { attractions[2], attractions[1] });
        var bothReady = ready.Wait(TimeSpan.FromSeconds(15));
        start.Set();
        Require(bothReady, "Concurrent workers failed to reach the start gate.");
        var results = await Task.WhenAll(t1, t2);
        var winners = results.Count(x => x.Outcome == TripWriteOutcome.Success);
        var conflicts = results.Count(x => x.Outcome == TripWriteOutcome.ConcurrencyConflict);
        Require(winners == 1 && conflicts == 1,
            $"Expected one Success and one ConcurrencyConflict; got {results[0].Outcome} and {results[1].Outcome}.");
        var winnerLeft = results[0].Outcome == TripWriteOutcome.Success;
        var expectedTitle = prefix + (winnerLeft ? " concurrency-left" : " concurrency-right");
        var expectedStops = winnerLeft
            ? new[] { attractions[0], attractions[2] }
            : new[] { attractions[2], attractions[1] };
        var after = await Actual(id);
        var actualStops = await ActualStops(id);
        var detail = await Detail(id);
        Require(after.Title == expectedTitle && !after.RowVersion.SequenceEqual(original.RowVersion),
            "Winning update title or RowVersion invalid.");
        Require(actualStops.Length == 2 && actualStops.Select(s => s.AttractionId).SequenceEqual(expectedStops),
            "Losing update left partial child changes or winner itinerary invalid.");
        Require(detail.InterestIds.SequenceEqual(new[] { interests[1] }), "Winning interest selection invalid.");
        Require(await Snapshot(id) != originalSnapshot, "Winner made no durable change.");
        Console.WriteLine("Concurrent same-trip outcomes: " + results[0].Outcome + " / " + results[1].Outcome);
    });
    await Run("Concurrent updates to different trips both commit with isolated RowVersions", async () =>
    {
        var idLeft = await CreateFixture("concurrency-independent-left-before");
        var idRight = await CreateFixture("concurrency-independent-right-before");
        var vLeft = (await Actual(idLeft)).RowVersion;
        var vRight = (await Actual(idRight)).RowVersion;
        using var ready = new CountdownEvent(2);
        using var start = new ManualResetEventSlim(false);
        Task<TripWriteResult> Launch(Guid id, string title, byte[] version, Guid[] stops) => Task.Run(async () =>
        {
            ready.Signal();
            if (!start.Wait(TimeSpan.FromSeconds(15)))
                throw new TimeoutException("Concurrent start gate timed out.");
            return await Save(owner, id, Update(title, version, stops));
        });
        var t1 = Launch(idLeft, "concurrency-independent-left-after", vLeft, new[] { attractions[0], attractions[2] });
        var t2 = Launch(idRight, "concurrency-independent-right-after", vRight, new[] { attractions[2], attractions[1] });
        var bothReady = ready.Wait(TimeSpan.FromSeconds(15));
        start.Set();
        Require(bothReady, "Concurrent workers failed to reach start gate.");
        var results = await Task.WhenAll(t1, t2);
        Require(results.All(x => x.Outcome == TripWriteOutcome.Success),
            $"Independent concurrent edits failed: {results[0].Outcome}, {results[1].Outcome}");
        var left = await Actual(idLeft);
        var right = await Actual(idRight);
        Require(left.Title == prefix + " concurrency-independent-left-after" &&
                right.Title == prefix + " concurrency-independent-right-after", "Cross-trip title contamination.");
        Require(!left.RowVersion.SequenceEqual(vLeft) && !right.RowVersion.SequenceEqual(vRight),
            "Independent concurrent RowVersions did not advance.");
        Require((await ActualStops(idLeft)).Select(s=>s.AttractionId).SequenceEqual(new[] { attractions[0], attractions[2] }) &&
                (await ActualStops(idRight)).Select(s=>s.AttractionId).SequenceEqual(new[] { attractions[2], attractions[1] }),
            "Cross-trip itinerary contamination.");
    });
}
catch(Exception ex) {failed++;Console.WriteLine("FAIL: setup/preflight — "+ex.GetType().Name+": "+ex.Message);}
finally
{
    if(preflightPassed)
    {
        try {await Cleanup();}
        catch(Exception ex){failed++;Console.WriteLine("FAIL: cleanup — "+ex.Message+"; fixture run ID: "+runId);}
    }
}
Console.WriteLine($"Batch B scenarios passed: {passed}; failures (including setup/cleanup): {failed}");
Console.WriteLine("Fixture cleanup: "+(cleaned?"PASS — zero application records":"NOT VERIFIED"));
Console.WriteLine("Routing: TEST-ONLY deterministic in-process values; external API calls: NONE");
Console.WriteLine("Actual concurrent SQL EF requests: EXECUTED; Swagger/HTTP: NOT EXECUTED");
return failed==0 && cleaned && passed==15?0:1;

sealed class InjectedFailure : Exception { }
sealed class FailSecondSave : SaveChangesInterceptor
{
    public int Calls {get;private set;}
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,InterceptionResult<int> result,CancellationToken cancellationToken=default)
    {
        if(++Calls==2) throw new InjectedFailure();
        return base.SavingChangesAsync(eventData,result,cancellationToken);
    }
}
sealed class SyntheticRouting : IRoutingService
{
    public Task<RouteEstimateResponse> ComputeAsync(PublicRouteWaypoint origin,PublicRouteWaypoint destination,IReadOnlyList<PublicRouteWaypoint> intermediateStops,string travelMode,CancellationToken cancellationToken=default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var points=new[]{origin}.Concat(intermediateStops).Append(destination).ToArray();
        var legs=Enumerable.Range(0,points.Length-1).Select(i=>new RouteLegDto{LegNumber=i+1,FromAttractionId=points[i].AttractionId,ToAttractionId=points[i+1].AttractionId,DistanceMeters=1000,DurationSeconds=600,Status="Available"}).ToArray();
        return Task.FromResult(new RouteEstimateResponse{RouteStatus="Available",TravelMode=travelMode,Source="SyntheticTestOnly",DistanceMeters=1000*legs.Length,DurationSeconds=600*legs.Length,LegResults=legs,Warnings=Array.Empty<string>(),CalculatedAtUtc=DateTimeOffset.UtcNow});
    }
}
