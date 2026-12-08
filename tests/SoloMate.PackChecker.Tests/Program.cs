using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.DTOs.PackChecker;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.PackChecker.Persistence;

var checks = 0;
void Check(bool result, string message)
{
    if (!result) throw new InvalidOperationException(message);
    Console.WriteLine("PASS " + message);
    checks++;
}

const string path = "/api/v1/me/pack-checker";
var name = "SoloMate_PackChecker_Test_" + Guid.NewGuid().ToString("N");
var cs = new SqlConnectionStringBuilder { DataSource = @"(localdb)\MSSQLLocalDB", InitialCatalog = "master",
    IntegratedSecurity = true, TrustServerCertificate = true, Pooling = false };
await using (var master = new SqlConnection(cs.ConnectionString))
{
    await master.OpenAsync();
    using var cmd = master.CreateCommand();
    cmd.CommandText = "SELECT CONVERT(int, SERVERPROPERTY('IsLocalDB'))";
    Check(Equals(await cmd.ExecuteScalarAsync(), 1), "test instance is LocalDB");
    cmd.CommandText = $"CREATE DATABASE [{name}]";
    await cmd.ExecuteNonQueryAsync();
}
cs.InitialCatalog = name;
var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(cs.ConnectionString).Options;
await using var db = new AppDbContext(options);
await db.Database.MigrateAsync();
var before = (await db.Database.GetAppliedMigrationsAsync()).ToArray();
var users = new[] { UserRole.Traveler, UserRole.Traveler, UserRole.SystemAdministrator }
    .Select((role,i) => new User { FullName = "Packing test", Email = $"packing{i}@example.invalid", Role = role, IsEmailVerified = true }).ToArray();
var families = users.Select(_ => Guid.NewGuid()).ToArray();
db.Users.AddRange(users);
for (var i = 0; i < users.Length; i++)
    db.RefreshSessions.Add(new RefreshSession { UserId = users[i].UserId, TokenFamilyId = families[i],
        TokenHash = RandomNumberGenerator.GetBytes(32), ExpiresAt = DateTime.UtcNow.AddHours(2) });
await db.SaveChangesAsync();

using (var disabled = await TestApi.Start(cs.ConnectionString, false))
{
    using var swagger = await disabled.Client.GetFromJsonAsync<JsonDocument>("/swagger/v1/swagger.json");
    Check(!swagger!.RootElement.GetProperty("paths").TryGetProperty(path, out _), "disabled module absent from Swagger");
    Check((await disabled.Client.GetAsync(path)).StatusCode == HttpStatusCode.NotFound, "disabled route absent");
    Check((await disabled.Client.GetAsync("/api/health/ready")).IsSuccessStatusCode, "existing ready endpoint before module migration");
}

using (var pending = await TestApi.Start(cs.ConnectionString, true))
{
    pending.SignIn(users[0], families[0], DateTime.UtcNow);
    Check((await pending.Client.GetAsync(path)).StatusCode == HttpStatusCode.ServiceUnavailable,
        "missing module schema returns a feature-specific 503");
    Check((await pending.Client.GetAsync("/api/health/ready")).IsSuccessStatusCode,
        "pending optional schema leaves existing health ready");
}

await using (var packing = PackCheckerDbContext.Open(cs.ConnectionString))
{
    await packing.Database.MigrateAsync();
    await packing.Database.MigrateAsync();
}
Check(before.SequenceEqual(await db.Database.GetAppliedMigrationsAsync()) &&
    !db.Database.GetPendingMigrations().Any() && await db.Users.CountAsync() == 3,
    "optional migration preserves existing users and shared migration inventory");

using var api = await TestApi.Start(cs.ConnectionString, true);
var client = api.Client;
using var document = await client.GetFromJsonAsync<JsonDocument>("/swagger/v1/swagger.json");
var routes = document!.RootElement.GetProperty("paths").GetProperty(path);
Check(routes.TryGetProperty("get", out _) && routes.TryGetProperty("put", out _), "Swagger exposes both authenticated operations");
Check((await client.GetAsync(path)).StatusCode == HttpStatusCode.Unauthorized, "anonymous read denied");
api.SignIn(users[2], families[2], DateTime.UtcNow);
Check((await client.GetAsync(path)).StatusCode == HttpStatusCode.Forbidden, "non-traveler denied");
api.SignIn(users[0], families[0], DateTime.UtcNow);

async Task<PackListResponse> Read() => (await client.GetFromJsonAsync<PackListResponse>(path))!;
async Task<PackListResponse> Save(SavePackRequest update)
{
    using var r = await client.PutAsJsonAsync(path, update);
    r.EnsureSuccessStatusCode();
    return (await r.Content.ReadFromJsonAsync<PackListResponse>())!;
}
var empty = await Read();
Check(empty.Revision == 0 && empty.Trip == null && !empty.Summary.AllSet, "new traveler starts empty");
var now = DateTimeOffset.UtcNow;
var passport = new PackItem { Id = "sample-0", Name = "Passport", Updated = now, Category = "Documents",
    Status = "handover", Holder = "Reception", Important = true, Due = now.AddMinutes(-1) };
var charger = new PackItem { Id = "phone-charger", Name = "Phone charger", Updated = now, Status = "atStay" };
var camera = new PackItem { Id = "mobile-23-1", Name = "Camera", Updated = now, Status = "inUse", Point = new(6.86,81.04) };
var trip = new PackTrip { Version = 1, Mode = "out", Stay = "Ella stay", Start = now, Checkout = now.AddDays(1), Items = [passport,charger,camera] };
var request = new SavePackRequest { ExpectedRevision = 0, Trip = trip, CurrentPhonePoint = new(6.9,81.1) };
var malformedPoint = request with { CurrentPhonePoint = new(190, 0) };
Check((await client.PutAsJsonAsync(path,malformedPoint)).StatusCode == HttpStatusCode.BadRequest,
    "invalid latitude rejected");
using (var missingLongitude = new StringContent(
    """{"expectedRevision":0,"currentPhonePoint":{"lat":1},"trip":{"version":1,"mode":"stay","stay":"Ella","start":"2026-12-07T08:00:00Z","checkout":"2026-12-09T08:00:00Z","items":[]}}""",
    System.Text.Encoding.UTF8, "application/json"))
    Check((await client.PutAsync(path,missingLongitude)).StatusCode == HttpStatusCode.BadRequest, "incomplete phone pin rejected");
var first = await Save(request);
Check(first.Revision == 1 && first.Summary.WarningItemIds.SequenceEqual([camera.Id]) && first.Summary.ReturnReminders.Single().IsDue,
    "outing protects stay items, detects departure, retains overdue handover reminder");
Check((await Save(request)).Revision == 1, "retry replays without increment");
api.SignIn(users[1], families[1], DateTime.UtcNow);
Check((await Read()).Trip == null, "second traveler cannot see first list");
api.SignIn(users[0], families[0], DateTime.UtcNow);
var checkout = request with { ExpectedRevision = 1, CurrentPhonePoint = null, Trip = trip with { Mode = "checkout" } };
var reviewed = await Save(checkout);
Check(reviewed.Summary.WarningItemIds.Length == 3 && !reviewed.Summary.AllSet, "checkout flags every unresolved item");
Check((await client.PutAsJsonAsync(path,request)).StatusCode == HttpStatusCode.Conflict, "stale writer receives conflict");
var invalid = checkout with { ExpectedRevision = 2, Trip = trip with { Items = [passport, passport] } };
Check((await client.PutAsJsonAsync(path,invalid)).StatusCode == HttpStatusCode.BadRequest && (await Read()).Revision == 2, "duplicate item rejected atomically");
var final = checkout with { ExpectedRevision = 2, Trip = trip with { Mode = "checkout", Items = [
    passport with { Status = "left", Holder = null, Due = null },charger with { Status = "packed" },camera with { Status = "withMe" }] }};
Check((await client.PutAsJsonAsync(path,final)).StatusCode == HttpStatusCode.BadRequest, "leaving a passport requires explicit confirmation");
var ready = await Save(final with { ConfirmedLeftItemIds = [passport.Id] });
Check(ready.Summary is { AllSet: true, Ready: 2, Confirmed: 3 } && ready.Summary.ReturnReminders.Length == 0, "collection clears reminders and completes checkout");
var edit = final with { ExpectedRevision = 3, Trip = final.Trip with { Items = [] } };
var race = await Task.WhenAll(client.PutAsJsonAsync(path,edit),client.PutAsJsonAsync(path,edit with { Trip = edit.Trip with { Stay = "Second stay" } }));
Check(race.Count(r => r.IsSuccessStatusCode) == 1 && race.Count(r => r.StatusCode == HttpStatusCode.Conflict) == 1 &&
    (await Read()).Revision == 4, "simultaneous edits cannot overwrite each other");
Check((await client.GetAsync("/api/health/ready")).IsSuccessStatusCode, "existing health still ready after module migration");
Console.WriteLine($"{checks} SQL and HTTP checks passed in {name}.");
if (args is ["--flutter", var checkoutPath])
    await FlutterJourney.Run(checkoutPath, cs.ConnectionString, users[1], families[1]);
