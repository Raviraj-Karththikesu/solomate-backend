using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Solo_Mate_backend.Interfaces.Services.Authentication;
using Solo_Mate_backend.Services.Authentication;
using SoloMate.LiveCheck;

// Live API check: every Swagger operation of the REAL host (the backend build output DLL started as a
// child process, ASPNETCORE_ENVIRONMENT=Development, loopback port) across four isolated LocalDB
// catalogues. Synthetic data only. Secrets are generated per run, passed only as child-process
// environment variables and never printed. No database is created, migrated or dropped here.

var root = Environment.GetEnvironmentVariable("SOLOMATE_TEST_BACKEND_ROOT") ?? FindRoot();
var dotnet = Environment.GetEnvironmentVariable("SOLOMATE_TEST_DOTNET") ?? "dotnet";
#if DEBUG
const string configuration = "Debug";
#else
const string configuration = "Release";
#endif
var dll = Environment.GetEnvironmentVariable("SOLOMATE_LIVECHECK_BACKEND_DLL")
          ?? Path.Combine(root, "bin", configuration, "net8.0", "Solo_Mate-backend.dll");
if (!File.Exists(dll)) throw new FileNotFoundException("Backend build output not found; build Solo_Mate-backend.csproj first.", dll);

var only = args.SkipWhile(a => a != "--profile").Skip(1).FirstOrDefault();
var resultsPath = args.SkipWhile(a => a != "--results").Skip(1).FirstOrDefault();
var swaggerOut = args.SkipWhile(a => a != "--swagger-out").Skip(1).FirstOrDefault();
var run = DateTime.UtcNow.ToString("MMddHHmmss", CultureInfo.InvariantCulture) + Convert.ToHexString(RandomNumberGenerator.GetBytes(2)).ToLowerInvariant();

Console.WriteLine($"SoloMate live API check run {run}");
Console.WriteLine($"Backend: {dll}");

// ---- per-run secrets (never printed) -------------------------------------------------------
var signingKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
var otpKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
var cursorKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
var issuer = "solomate-livecheck-" + run;
var audience = "solomate-livecheck-api-" + run;
var blocklist = Path.Combine(Path.GetTempPath(), $"solomate-livecheck-blocklist-{run}.txt");
await File.WriteAllLinesAsync(blocklist, ["# synthetic live-check entries", "passwordpassword1", "123456789012345", "solomatesolomate"]);

Dictionary<string, string> Common(string database)
{
    var env = new Dictionary<string, string>
    {
        ["ASPNETCORE_ENVIRONMENT"] = "Development",
        ["DOTNET_ENVIRONMENT"] = "Development",
        ["ConnectionStrings__SoloMate"] = Database.ConnectionString(database),
        ["Jwt__Enabled"] = "true",
        ["Jwt__Issuer"] = issuer,
        ["Jwt__Audience"] = audience,
        ["Jwt__SigningKey"] = signingKey,
        ["Authentication__ApiEnabled"] = "true",
        ["Authentication__Otp__SecretKeyBase64"] = otpKey,
        ["Authentication__PasswordBlocklistPath"] = blocklist,
        ["Logging__LogLevel__Default"] = "Warning",
        ["Logging__LogLevel__Microsoft.AspNetCore"] = "Warning"
    };
    var n = 0;
    foreach (var operation in Enum.GetValues<AuthRateLimitOperation>())
        foreach (var dimension in Enum.GetValues<AuthRateLimitDimension>())
        {
            env[$"Authentication__RateLimits__{n}__Operation"] = operation.ToString();
            env[$"Authentication__RateLimits__{n}__Dimension"] = dimension.ToString();
            env[$"Authentication__RateLimits__{n}__PermitLimit"] = "10000";
            env[$"Authentication__RateLimits__{n}__Window"] = "00:01:00";
            n++;
        }
    return env;
}

void TripPlanning(Dictionary<string, string> env, DatabaseIdentity id)
{
    env["TripPlanning__Enabled"] = "true";
    env["TripPlanning__ApprovedDatabaseName"] = id.DatabaseName;
    env["TripPlanning__ApprovedDatabaseServer"] = Database.Server;
    env["TripPlanning__ApprovedDatabaseGuid"] = id.DatabaseGuid.ToString("D");
}

void NotificationsApi(Dictionary<string, string> env)
{
    env["Notifications__ApiEnabled"] = "true";
    env["Notifications__Enabled"] = "true";
    env["Notifications__Worker__Enabled"] = "true";
    env["Notifications__Worker__PollSeconds"] = "1";
    env["Notifications__Worker__BatchSize"] = "50";
}

var approvedSlug = "livecheck-" + run;
const string reportOrigin = "LiveCheckOrigin";

var profiles = new List<LiveProfile>
{
    new("Core", "SoloMate_LiveCheck_Core_20261129",
        ["Health", "Authentication", "HelpMe", "Notifications", "TripPlanning", "Administration", "Security"], id =>
        {
            var env = Common(id.DatabaseName);
            TripPlanning(env, id);
            env["Administration__Enabled"] = "true";
            env["Administration__RestorationProvenanceApproved"] = "false";
            env["Administration__ApprovedDatabase__DataSource"] = Database.Server;
            env["Administration__ApprovedDatabase__ServerName"] = id.ServerName;
            env["Administration__ApprovedDatabase__DatabaseName"] = id.DatabaseName;
            env["Administration__ApprovedDatabase__DatabaseGuid"] = id.DatabaseGuid.ToString("D");
            env["Administration__ApprovedCategorySlugs__0"] = approvedSlug;
            env["Administration__ApprovedReportOrigins__0"] = reportOrigin;
            env["HelpMe__Enabled"] = "true";
            env["HelpMe__Categories__0"] = "DIRECTIONS";
            env["HelpMe__Categories__1"] = "TRANSPORT";
            env["HelpMe__Categories__2"] = "LANGUAGE";
            env["HelpMe__Urgencies__0"] = "NORMAL";
            env["HelpMe__Urgencies__1"] = "URGENT";
            NotificationsApi(env);
            env["Notifications__HelpMeProducerEnabled"] = "true";
            return env;
        }),
    new("ConnectMe", "SoloMate_Prasanna_ConnectMe_Release08",
        ["Health", "Authentication", "ConnectMe", "Notifications"], id =>
        {
            var env = Common(id.DatabaseName);
            env["ConnectMe__Enabled"] = "true";
            env["ConnectMe__CursorSigningKey"] = cursorKey;
            NotificationsApi(env);
            env["Notifications__ConnectMeProducerEnabled"] = "true";
            return env;
        }),
    new("ServiceProvider", "SoloMate_Vimaltan_ServiceProvider_Release08",
        ["Health", "Authentication", "ServiceProvider"], id =>
        {
            var env = Common(id.DatabaseName);
            env["ServiceProviders__Enabled"] = "true";
            env["ServiceProviders__ApprovedDatabase__DataSource"] = Database.Server;
            env["ServiceProviders__ApprovedDatabase__ServerName"] = id.ServerName;
            env["ServiceProviders__ApprovedDatabase__DatabaseGuid"] = id.DatabaseGuid.ToString("D");
            // Synthetic upload policy. No storage is registered, so uploads fail closed with 503.
            env["ServiceProviders__Uploads__MaxMediaBytes"] = "5242880";
            env["ServiceProviders__Uploads__MaxDocumentBytes"] = "10485760";
            env["ServiceProviders__Uploads__MediaContentTypes__0"] = "image/png";
            env["ServiceProviders__Uploads__DocumentContentTypes__0"] = "application/pdf";
            env["ServiceProviders__Uploads__DocumentContentTypes__1"] = "image/png";
            env["ServiceProviders__Uploads__DocumentTypes__0"] = "BUSINESS_REGISTRATION";
            env["ServiceProviders__Uploads__MaxMediaPerListing"] = "10";
            env["ServiceProviders__Uploads__RequireMalwareScan"] = "false";
            return env;
        }),
    new("HomeProfile", "SoloMateDb_ProfileIntegration_e31526b_Recovery",
        ["Health", "Authentication", "HomeProfile", "TripPlanning"], id =>
        {
            var env = Common(id.DatabaseName);
            env["HomeProfileSettingsDemo__Enabled"] = "true";
            TripPlanning(env, id);
            return env;
        })
};

var results = new List<CallResult>();
var hostSummaries = new List<(string Profile, int Pid, int Port, int SwaggerOps, int Covered, bool PortFreed, string? Error)>();
var allSwagger = new HashSet<string>(StringComparer.Ordinal);
var allCovered = new HashSet<string>(StringComparer.Ordinal);

try
{
    foreach (var profile in profiles.Where(p => only is null || p.Name.Equals(only, StringComparison.OrdinalIgnoreCase)))
    {
        Console.WriteLine();
        Console.WriteLine($"=== Profile {profile.Name} ({profile.Database}) ===");
        var identity = await Database.ReadIdentityAsync(profile.Database);
        var guard = new LiveApi(profile.Name, new HttpClient(), results);
        guard.SwaggerOperations.Add("CHECK -");
        guard.Assert(identity.DatabaseName == profile.Database && identity.Migrations == 11 && identity.Tables == 56,
            $"isolated catalogue identity read at run time (11 migrations, {identity.Tables} tables)");

        var env = profile.Environment(identity);
        await using var host = HostProcess.Start(dotnet, dll, root, env);
        using var client = new HttpClient { BaseAddress = new Uri(host.BaseUrl), Timeout = TimeSpan.FromSeconds(60) };
        string? error = null;
        var api = new LiveApi(profile.Name, client, results);
        try
        {
            await host.WaitReadyAsync(client, TimeSpan.FromSeconds(120));
            Console.WriteLine($"  host PID {host.Pid} listening on 127.0.0.1:{host.Port}");
            await api.LoadSwaggerAsync();
            api.SwaggerOperations.Add("CHECK -");
            var schemes = api.SwaggerRoot.TryGetProperty("components", out var comp) && comp.TryGetProperty("securitySchemes", out var s)
                ? s.EnumerateObject().Select(p => p.Name).ToArray() : [];
            api.Assert(schemes.Length > 0, "Swagger documents a JWT bearer security scheme (" + string.Join(",", schemes) + ")");
            var ctx = new Ctx(api, new Seeder(profile.Database, run), profile);
            ctx.Jwt = (issuer, audience, Convert.FromBase64String(signingKey));
            if (swaggerOut is not null)
            {
                Directory.CreateDirectory(swaggerOut);
                await File.WriteAllTextAsync(Path.Combine(swaggerOut, $"{profile.Name}.swagger.json"),
                    await client.GetStringAsync("/swagger/v1/swagger.json"));
            }
            foreach (var module in profile.Modules)
            {
                Console.WriteLine($"  -- {module}");
                try
                {
                    switch (module)
                    {
                        case "Health": await Scenarios.HealthAsync(ctx); break;
                        case "Authentication": await Scenarios.AuthenticationAsync(ctx); break;
                        case "HelpMe": await Scenarios.HelpMeAsync(ctx); break;
                        case "TripPlanning": await Scenarios.TripPlanningAsync(ctx); break;
                        case "Administration": await Scenarios.AdministrationAsync(ctx, approvedSlug, reportOrigin); break;
                        case "ConnectMe": ctx.NotificationRecipient = await Scenarios.ConnectMeAsync(ctx); break;
                        case "ServiceProvider": await Scenarios.ServiceProviderAsync(ctx); break;
                        case "HomeProfile": await Scenarios.HomeProfileAsync(ctx); break;
                        case "Security": await Scenarios.SecurityAsync(ctx); break;
                        case "Notifications":
                            var other = await ctx.UserAsync("nt-provider", Solo_Mate_backend.Enums.UserRole.ServiceProvider);
                            await Scenarios.NotificationsAsync(ctx, ctx.NotificationRecipient
                                ?? throw new InvalidOperationException("No notification recipient was produced."), other);
                            break;
                    }
                }
                catch (Exception e)
                {
                    api.Assert(false, $"{module} scenario aborted: {e.GetType().Name}: {Redact.Snippet(e.Message, 300)}");
                }
            }

            foreach (var op in api.SwaggerOperations.Where(o => o != "CHECK -").Order())
            {
                allSwagger.Add(op);
                if (api.Covered.Contains(op)) allCovered.Add(op);
                else api.Assert(false, $"Swagger operation not live-called with its expected status: {op}");
            }
        }
        catch (Exception e)
        {
            error = Redact.Snippet(e.Message, 2000);
            api.SwaggerOperations.Add("CHECK -");
            api.Assert(false, $"host startup failed: {error}");
        }
        finally
        {
            var freed = await host.StopAsync();
            api.Assert(freed, $"host stopped and port {host.Port} released");
            hostSummaries.Add((profile.Name, host.Pid, host.Port, api.SwaggerOperations.Count(o => o != "CHECK -"),
                api.Covered.Count, freed, error));
        }
    }
}
finally
{
    try { File.Delete(blocklist); } catch (IOException) { }
}

// ---- Coverage versus the source inventory ---------------------------------------------------
var inventory = ReadInventory(Path.Combine(root, "BACKEND_API_INVENTORY.csv"));
var notLiveCallable = new Dictionary<string, string>(StringComparer.Ordinal)
{
    ["GET /api/v1/me/profile"] = "ProfileController is not registered by any feature provider (proposal P-3); superseded by GET /api/v1/me/profile/details"
};

Console.WriteLine();
Console.WriteLine("=== Per-operation results ===");
foreach (var group in results.Where(r => r.Method != "CHECK").GroupBy(r => (r.Profile, Key: r.Method + " " + r.Template)).OrderBy(g => g.Key.Profile).ThenBy(g => g.Key.Key))
{
    var statuses = string.Join(",", group.Select(r => r.Status).Distinct());
    var pass = group.All(r => r.Pass);
    Console.WriteLine($"{(pass ? "PASS" : "FAIL")}  {group.Key.Profile,-15} {group.Key.Key,-75} calls={group.Count(),-3} statuses={statuses}");
}

Console.WriteLine();
Console.WriteLine("=== Hosts ===");
foreach (var h in hostSummaries)
    Console.WriteLine($"{h.Profile,-15} pid={h.Pid,-6} port={h.Port,-6} swaggerOps={h.SwaggerOps,-4} covered={h.Covered,-4} portFreed={h.PortFreed}" +
                      (h.Error is null ? "" : " ERROR"));

Console.WriteLine();
Console.WriteLine("=== Swagger coverage versus inventory ===");
var full = only is null;
var uncovered = new List<string>();
foreach (var op in inventory.Order())
{
    if (allCovered.Contains(op)) continue;
    if (notLiveCallable.TryGetValue(op, out var reason)) { Console.WriteLine($"NOT LIVE-CALLABLE  {op}  — {reason}"); continue; }
    uncovered.Add(op);
}
var extra = allSwagger.Where(o => !inventory.Contains(o)).Order().ToArray();
Console.WriteLine($"Inventory operations: {inventory.Count}");
Console.WriteLine($"Distinct Swagger operations across hosts: {allSwagger.Count}");
Console.WriteLine($"Live-called with expected status: {allCovered.Count}");
Console.WriteLine($"Explicitly not live-callable: {notLiveCallable.Count(k => inventory.Contains(k.Key) && !allCovered.Contains(k.Key))}");
foreach (var op in extra) Console.WriteLine($"SWAGGER-ONLY (not in inventory)  {op}");
if (full) foreach (var op in uncovered) Console.WriteLine($"UNCOVERED  {op}");

var failures = results.Where(r => !r.Pass).ToList();
var passed = results.Count - failures.Count;
if (resultsPath is not null)
{
    var csv = new StringBuilder("Profile,Name,Method,Template,Status,Expected,Pass\n");
    foreach (var r in results)
        csv.Append(CultureInfo.InvariantCulture, $"\"{r.Profile}\",\"{r.Name.Replace("\"", "'")}\",{r.Method},\"{r.Template}\",{r.Status},\"{string.Join('|', r.Expected)}\",{r.Pass}\n");
    await File.WriteAllTextAsync(resultsPath, csv.ToString());
}

Console.WriteLine();
Console.WriteLine("=== Summary ===");
foreach (var f in failures) Console.WriteLine($"FAILED  {f.Profile}: {f.Method} {f.Template} — {f.Name} [{f.Status}] {f.Note}");
var coverageOk = !full || (uncovered.Count == 0 && extra.Length == 0);
Console.WriteLine($"Checks passed: {passed}/{results.Count}; failures: {failures.Count}; inventory coverage {(coverageOk ? "COMPLETE" : "INCOMPLETE")}; " +
                  $"hosts stopped with ports released: {hostSummaries.Count(h => h.PortFreed)}/{hostSummaries.Count}");
Console.WriteLine(failures.Count == 0 && coverageOk && hostSummaries.All(h => h.PortFreed) ? "LIVE CHECK PASSED" : "LIVE CHECK FAILED");
return failures.Count == 0 && coverageOk ? 0 : 1;

static string FindRoot()
{
    var dir = new DirectoryInfo(AppContext.BaseDirectory);
    while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Solo_Mate-backend.csproj"))) dir = dir.Parent;
    return dir?.FullName ?? throw new InvalidOperationException("Repository root not found; set SOLOMATE_TEST_BACKEND_ROOT.");
}

static HashSet<string> ReadInventory(string path)
{
    var set = new HashSet<string>(StringComparer.Ordinal);
    foreach (var line in File.ReadLines(path).Skip(1))
    {
        var cells = Regex.Matches(line, "\"((?:[^\"]|\"\")*)\"").Select(m => m.Groups[1].Value).ToArray();
        if (cells.Length < 4) continue;
        var route = Regex.Replace(cells[3], @"\{(\w+):[^}]+\}", "{$1}");
        set.Add(cells[2].ToUpperInvariant() + " " + route);
    }
    return set;
}

internal sealed record LiveProfile(string Name, string Database, string[] Modules, Func<DatabaseIdentity, Dictionary<string, string>> Environment);
