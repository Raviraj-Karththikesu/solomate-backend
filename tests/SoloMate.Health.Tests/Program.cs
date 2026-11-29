using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Solo_Mate_backend.Configurations;
using Solo_Mate_backend.Controllers;
using Solo_Mate_backend.Controllers.Authentication;
using Solo_Mate_backend.Controllers.HelpMe;
using Solo_Mate_backend.Controllers.Notifications;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.Services.TripPlanning;
using Solo_Mate_backend.Services.TripPlanning.GoogleMaps;

// Health/readiness and Swagger security documentation tests. Uses a fresh isolated LocalDB
// catalogue; for the "schema current" case the fixture records migration IDs in that test
// catalogue's history table (no migration is executed anywhere).
var passed = 0;
var failures = new List<string>();
void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException(name);
    passed++;
    Console.WriteLine("PASS " + name);
}

var connection = await CreateDatabaseAsync();
const string Unreachable = "Server=tcp:127.0.0.1,1;Database=SoloMate_Unreachable;User ID=synthetic;Password=synthetic-not-a-secret;Connect Timeout=2;TrustServerCertificate=True";

async Task<(WebApplication App, HttpClient Client)> Host(string db, string environment, Action<IServiceCollection>? extra = null)
{
    var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = environment });
    builder.Logging.ClearProviders();
    builder.WebHost.UseUrls("http://127.0.0.1:0");
    builder.Services.AddDbContext<AppDbContext>(o => o.UseSqlServer(db));
    extra?.Invoke(builder.Services);
    builder.Services.AddControllers().ConfigureApplicationPartManager(m =>
    {
        m.ApplicationParts.Clear();
        m.ApplicationParts.Add(new AssemblyPart(typeof(HealthController).Assembly));
        m.FeatureProviders.Add(new AuthenticationControllerFeatureProvider(true));
        m.FeatureProviders.Add(new HelpMeControllerFeatureProvider(true));
        m.FeatureProviders.Add(new NotificationsControllerFeatureProvider(true));
    });
    builder.Services.AddEndpointsApiExplorer();
    builder.Services.AddSwaggerGen();
    builder.Services.AddSoloMateSwaggerSecurity();
    var app = builder.Build();
    app.UseSwagger();
    app.MapControllers();
    await app.StartAsync();
    var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
    return (app, new HttpClient { BaseAddress = new Uri(address) });
}

async Task<(HttpStatusCode Status, JsonElement Body, string Raw)> Get(HttpClient client, string path)
{
    var response = await client.GetAsync(path);
    var raw = await response.Content.ReadAsStringAsync();
    return (response.StatusCode, JsonDocument.Parse(raw).RootElement.Clone(), raw);
}

var scenarios = new List<(string, Func<Task>)>();

scenarios.Add(("liveness and legacy contract", async () =>
{
    var (app, client) = await Host(connection, "Development");
    await using var hostApp = app; using var hostClient = client;
    var live = await Get(client, "/api/health/live");
    Check(live.Status == HttpStatusCode.OK && live.Body.GetProperty("status").GetString() == "Alive", "live -> 200 Alive");
    var legacy = await Get(client, "/api/health");
    var names = legacy.Body.EnumerateObject().Select(p => p.Name).ToArray();
    Check(legacy.Status == HttpStatusCode.OK && names.SequenceEqual(new[] { "application", "status", "database", "timestamp" }) &&
          legacy.Body.GetProperty("database").GetString() == "Connected", "legacy /api/health unchanged (200, same fields)");
}));

scenarios.Add(("readiness reports pending migrations without applying them", async () =>
{
    var (app, client) = await Host(connection, "Development");
    await using var hostApp = app; using var hostClient = client;
    var ready = await Get(client, "/api/health/ready");
    Check(ready.Status == HttpStatusCode.ServiceUnavailable && ready.Body.GetProperty("checks").GetProperty("schema").GetString() == "MigrationsPending",
        "schema without migration history -> 503 MigrationsPending");
    await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(connection).Options);
    Check(!(await db.Database.GetAppliedMigrationsAsync()).Any(), "readiness applied nothing");
}));

scenarios.Add(("readiness ready when schema history matches the model", async () =>
{
    await using (var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(connection).Options))
    {
        await db.Database.ExecuteSqlRawAsync(
            "CREATE TABLE [__EFMigrationsHistory] ([MigrationId] nvarchar(150) NOT NULL PRIMARY KEY, [ProductVersion] nvarchar(32) NOT NULL)");
        foreach (var id in db.Database.GetMigrations())
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO [__EFMigrationsHistory] VALUES ({id}, {"8.0.22"})");
    }
    var (app, client) = await Host(connection, "Development");
    await using var hostApp = app; using var hostClient = client;
    var ready = await Get(client, "/api/health/ready");
    Check(ready.Status == HttpStatusCode.OK && ready.Body.GetProperty("status").GetString() == "Ready" &&
          ready.Body.GetProperty("checks").GetProperty("schema").GetString() == "Current", "connected + current schema -> 200 Ready");
    var deps = ready.Body.GetProperty("optionalDependencies").EnumerateArray()
        .ToDictionary(d => d.GetProperty("name").GetString()!, d => d.GetProperty("state").GetString());
    Check(deps.Count == 6 && deps.Values.All(v => v == "NotRegistered"), "optional dependencies listed; none registered in this host");
}));

scenarios.Add(("optional dependency states", async () =>
{
    var settings = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
    {
        ["GoogleMaps:Routes:Enabled"] = "true", ["GoogleMaps:ApiKey"] = "SYNTHETIC-TEST-KEY-not-a-google-credential"
    }).Build();
    void TripPlanning(IServiceCollection s) => s.AddTripPlanningModule(TripPlanningApprovedPolicies.CreateWritePolicy(),
        TripPlanningApprovedPolicies.CreateLifecyclePolicy(), TripPlanningApprovedPolicies.CreateSchedulingOptions());

    var (app1, c1) = await Host(connection, "Development", TripPlanning);
    var unavailable = await Get(c1, "/api/health/ready");
    await app1.DisposeAsync(); c1.Dispose();
    var (app2, c2) = await Host(connection, "Development", s => { TripPlanning(s); s.AddGoogleMapsIntegration(settings); });
    var configured = await Get(c2, "/api/health/ready");
    await app2.DisposeAsync(); c2.Dispose();
    string Routing(JsonElement body) => body.GetProperty("optionalDependencies").EnumerateArray()
        .Single(d => d.GetProperty("name").GetString() == "routing").GetProperty("state").GetString()!;
    Check(Routing(unavailable.Body) == "NotConfigured" && Routing(configured.Body) == "Configured",
        "routing: Unavailable default -> NotConfigured; Google enabled -> Configured");
    Check(!configured.Raw.Contains("SYNTHETIC-TEST-KEY") && !configured.Raw.Contains("googleapis"), "no key or endpoint disclosed");
}));

scenarios.Add(("unreachable database", async () =>
{
    var (app, client) = await Host(Unreachable, "Development");
    await using var hostApp = app; using var hostClient = client;
    var live = await Get(client, "/api/health/live");
    var ready = await Get(client, "/api/health/ready");
    var legacy = await Get(client, "/api/health");
    Check(live.Status == HttpStatusCode.OK, "liveness stays 200 when the database is down");
    Check(ready.Status == HttpStatusCode.ServiceUnavailable && ready.Body.GetProperty("checks").GetProperty("database").GetString() is "Unavailable" or "Timeout",
        "readiness -> 503 Unavailable/Timeout");
    Check(legacy.Status == HttpStatusCode.ServiceUnavailable && legacy.Body.GetProperty("database").GetString() == "Disconnected", "legacy -> 503 Disconnected");
    Check(new[] { ready.Raw, legacy.Raw }.All(r => !r.Contains("127.0.0.1") && !r.Contains("synthetic-not-a-secret") && !r.Contains("Server=")),
        "no connection details or exception text in responses");
}));

scenarios.Add(("non-Development readiness hides dependency detail", async () =>
{
    var (app, client) = await Host(connection, "Staging");
    await using var hostApp = app; using var hostClient = client;
    var ready = await Get(client, "/api/health/ready");
    Check(ready.Status == HttpStatusCode.OK && !ready.Body.TryGetProperty("optionalDependencies", out _),
        "outside Development only status and core checks are returned");
}));

scenarios.Add(("Swagger JWT security documentation", async () =>
{
    var (app, client) = await Host(connection, "Development");
    await using var hostApp = app; using var hostClient = client;
    using var doc = JsonDocument.Parse(await client.GetStringAsync("/swagger/v1/swagger.json"));
    var root = doc.RootElement;
    var scheme = root.GetProperty("components").GetProperty("securitySchemes").GetProperty("Bearer");
    Check(scheme.GetProperty("type").GetString() == "http" && scheme.GetProperty("scheme").GetString() == "bearer" &&
          scheme.GetProperty("bearerFormat").GetString() == "JWT", "Bearer JWT scheme documented");
    JsonElement Op(string path, string method) => root.GetProperty("paths").GetProperty(path).GetProperty(method);
    bool Secured(JsonElement op) => op.TryGetProperty("security", out var s) && s.GetArrayLength() > 0;
    Check(!Secured(Op("/api/health", "get")) && !Secured(Op("/api/health/ready", "get")) && !Secured(Op("/api/health/live", "get")),
        "health endpoints are anonymous in the document");
    Check(!Secured(Op("/api/auth/login", "post")) && !Secured(Op("/api/auth/register", "post")), "AllowAnonymous auth endpoints stay open");
    var logout = Op("/api/auth/logout", "post");
    Check(Secured(logout) && logout.GetProperty("responses").TryGetProperty("401", out _), "logout documents Bearer + 401");
    var create = Op("/api/v1/help-requests", "post");
    Check(Secured(create) && create.GetProperty("responses").GetProperty("403").GetProperty("description").GetString()!.Contains("TRAVELER"),
        "role-protected operation documents Bearer + 403 with role");
    Check(Secured(Op("/api/v1/me/notifications", "get")), "notifications secured in the document");
}));

foreach (var (name, run) in scenarios)
{
    try { await run(); }
    catch (Exception e) { failures.Add(name); Console.WriteLine($"FAIL [{name}] {e.GetType().Name}: {e.Message}"); }
}
Console.WriteLine($"Health and Swagger results: {passed} checks passed; {failures.Count} scenario(s) failed of {scenarios.Count}");
Console.WriteLine("Database: isolated LocalDB catalogue (no migration executed) | Network: loopback only");
return failures.Count == 0 ? 0 : 1;

static async Task<string> CreateDatabaseAsync()
{
    var name = "SoloMate_Health_Test_" + Guid.NewGuid().ToString("N");
    var builder = new SqlConnectionStringBuilder
    {
        DataSource = @"(localdb)\MSSQLLocalDB", InitialCatalog = "master", IntegratedSecurity = true, Pooling = false,
        TrustServerCertificate = true, ConnectRetryCount = 0
    };
    await using (var master = new SqlConnection(builder.ConnectionString))
    {
        await master.OpenAsync();
        using var command = master.CreateCommand();
        command.CommandText = "SELECT CONVERT(int, SERVERPROPERTY('IsLocalDB'))";
        if (!Equals(await command.ExecuteScalarAsync(), 1)) throw new InvalidOperationException("LocalDB required.");
        command.CommandText = $"CREATE DATABASE [{name}]";
        await command.ExecuteNonQueryAsync();
    }
    builder.InitialCatalog = name;
    await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(builder.ConnectionString).Options);
    await db.GetService<IRelationalDatabaseCreator>().CreateTablesAsync();
    Console.WriteLine($"Created isolated database {name}");
    return builder.ConnectionString;
}
