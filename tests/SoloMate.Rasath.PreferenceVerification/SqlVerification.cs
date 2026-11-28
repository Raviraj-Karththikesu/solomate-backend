// CI-only verification. This file belongs to the isolated verification test project.
// It must not be copied to production application code.

using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Solo_Mate_backend.Controllers;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.DTOs.Settings;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Repositories;
using Solo_Mate_backend.Services;
using Solo_Mate_backend.Services.Authentication;

namespace SoloMate.Rasath.PreferenceVerification;

internal static class SqlVerification
{
    private const string Prefix = "SoloMate_Rasath_CI_";


    internal static async Task ExecuteAsync()
    {
        // Prevent accidental local or shared-database access.
        if (Environment.GetEnvironmentVariable("GITHUB_ACTIONS") != "true")
        {
            Console.WriteLine("SQL verification skipped outside GitHub Actions.");
            return;
        }

        string master = Environment.GetEnvironmentVariable("SOLOMATE_CI_SQL_MASTER")
            ?? throw new InvalidOperationException("Missing CI-only SQL connection configuration.");

        Console.WriteLine("START: Isolated SQL verification");
        await RunAsync(master);
    }

    private static UpdateUserPreferenceRequest Request(
        string language, string theme, DateTimeOffset? version) => new()
    {
        PreferredLanguageCode = language,
        Theme = theme,
        ExpectedVersion = version
    };

    private static void Check(bool condition, string code)
    {
        if (!condition) throw new InvalidOperationException("FAILED: " + code);
        Console.WriteLine("PASS: " + code);
    }

    private static async Task RunAsync(string rawMaster)
    {
        var master = new SqlConnectionStringBuilder(rawMaster);
        if (master.DataSource != "127.0.0.1,1433" ||
            !master.InitialCatalog.Equals("master", StringComparison.OrdinalIgnoreCase) ||
            !master.TrustServerCertificate ||
            !master.UserID.Equals("sa", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Refusing non-ephemeral or non-loopback SQL server.");
        }

        var name = Prefix + Guid.NewGuid().ToString("N");
        var database = new SqlConnectionStringBuilder(master.ConnectionString)
        {
            InitialCatalog = name
        };
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(database.ConnectionString, sql => sql.CommandTimeout(90))
            .Options;

        Console.WriteLine("START: SQL readiness check");
        await WaitForSqlAsync(master.ConnectionString);
        Console.WriteLine("PASS: SQL service ready");
        bool created = false;
        try
        {
            await ExecuteMasterAsync(master.ConnectionString, "CREATE DATABASE [" + name + "]");
            created = true;
            Console.WriteLine("CI database created (unique ephemeral identifier).");

            await using (var setup = new AppDbContext(options))
            {
                Console.WriteLine("START: Apply approved migrations");
                await setup.Database.MigrateAsync();
                Console.WriteLine("PASS: Migration execution completed");
                var applied = (await setup.Database.GetAppliedMigrationsAsync()).ToArray();
                Check(applied.Length == 8, "SQL-01 approved eight migrations applied");
            }

            Guid owner = await AddUserAsync(options, UserRole.Traveler, true);
            var first = await SaveAsync(options, owner, Request("en", "System", null));
            Check(first is not null, "SQL-02 initial preference creation with null version");
            var createdVersion = first!.UpdatedAtUtc;
            Check(createdVersion.Offset == TimeSpan.Zero, "SQL-03 initial version UTC");

            await using (var verify = new AppDbContext(options))
            {
                var row = await verify.UserPreferences.AsNoTracking().SingleAsync(p => p.UserId == owner);
                Check(row.UpdatedAtUtc == createdVersion && !row.HelpingModeEnabled,
                    "SQL-04 persisted first version and default helping mode");
            }

            var current = await SaveAsync(options, owner, Request("ta", "Dark", createdVersion));
            Check(current is not null && current.UpdatedAtUtc > createdVersion,
                "SQL-05 successful current-version update with monotonic version");
            var v2 = current!.UpdatedAtUtc;

            await ExpectConflictAsync(options, owner, Request("fr", "Light", createdVersion));
            await ExpectConflictAsync(options, owner, Request("fr", "Light", null));
            Check((await ReadAsync(options, owner)).UpdatedAtUtc == v2,
                "SQL-06 stale and null-version updates rejected without mutation");

            var two = new Task<Exception?>[]
            {
                AttemptAsync(options, owner, Request("si", "Light", v2)),
                AttemptAsync(options, owner, Request("de", "System", v2))
            };
            var outcomes = await Task.WhenAll(two);
            Check(outcomes.Count(e => e is null) == 1 &&
                  outcomes.Count(e => e is ProfileConflictException) == 1,
                "SQL-07 concurrent writes: exactly one success, one conflict");
            var v3 = (await ReadAsync(options, owner)).UpdatedAtUtc;
            Check(v3 > v2, "SQL-08 concurrent winning version advanced");

            // Make precision test independent of wall-clock scheduling.
            var seeded = DateTimeOffset.UtcNow.AddHours(1).AddTicks(7);
            await using (var seed = new AppDbContext(options))
            {
                await seed.UserPreferences.Where(p => p.UserId == owner)
                    .ExecuteUpdateAsync(s => s.SetProperty(p => p.UpdatedAtUtc, seeded));
            }
            var readSeed = await ReadAsync(options, owner);
            Check(readSeed.UpdatedAtUtc == seeded, "SQL-09 datetimeoffset(7) exact round-trip");
            var next = await SaveAsync(options, owner, Request("en", "Light", readSeed.UpdatedAtUtc));
            Check(next is not null && next.UpdatedAtUtc == seeded.AddTicks(1),
                "SQL-10 seven-digit timestamp precision and uniqueness");
            var v4 = next!.UpdatedAtUtc;

            await using (var help = new AppDbContext(options))
            {
                await help.UserPreferences.Where(p => p.UserId == owner)
                    .ExecuteUpdateAsync(s => s.SetProperty(p => p.HelpingModeEnabled, true));
            }
            var afterHelp = await SaveAsync(options, owner, Request("en", "Dark", v4));
            Check(afterHelp is not null && (await ReadAsync(options, owner)).HelpingModeEnabled,
                "SQL-11 theme/language mutation preserves HelpingModeEnabled");
            var v5 = afterHelp!.UpdatedAtUtc;

            // Test a separate concurrent SQL writer. This is NOT a substitute for
            // real HelpMe integration-path verification by its module owner.
            await using (var off = new AppDbContext(options))
            {
                await off.UserPreferences.Where(p => p.UserId == owner)
                    .ExecuteUpdateAsync(s => s.SetProperty(p => p.HelpingModeEnabled, false));
            }
            var concurrentResults = await Task.WhenAll(
                SaveAsync(options, owner, Request("ta", "Light", v5)),
                ToggleHelpingModeAsync(options, owner, true));
            Check(concurrentResults[0] is not null && (await ReadAsync(options, owner)).HelpingModeEnabled,
                "SQL-12 simultaneous independent HelpingMode column update preserved");

            var beforeBad = await ReadAsync(options, owner);
            bool rejected = false;
            try
            {
                await SaveAsync(options, owner,
                    Request("de", "UnapprovedTheme", beforeBad.UpdatedAtUtc));
            }
            catch (SqlException)
            {
                rejected = true;
            }
            var afterBad = await ReadAsync(options, owner);
            Check(rejected && beforeBad.UpdatedAtUtc == afterBad.UpdatedAtUtc &&
                  beforeBad.ThemeMode == afterBad.ThemeMode &&
                  beforeBad.LanguageCode == afterBad.LanguageCode &&
                  beforeBad.HelpingModeEnabled == afterBad.HelpingModeEnabled,
                "SQL-13 failed constraint write rolls back intact");

            Guid inactive = await AddUserAsync(options, UserRole.Traveler, false);
            Guid admin = await AddUserAsync(options, UserRole.SystemAdministrator, true);
            Check(await SaveAsync(options, inactive, Request("en", "System", null)) is null &&
                  await SaveAsync(options, admin, Request("en", "System", null)) is null,
                "SQL-14 inactive/non-traveler owners cannot create preferences");
            await using (var check = new AppDbContext(options))
            {
                Check(!await check.UserPreferences.AnyAsync(p => p.UserId == inactive || p.UserId == admin),
                    "SQL-15 denied accounts leave no preference rows");
            }

            Guid other = await AddUserAsync(options, UserRole.Traveler, true);
            var otherPreference = await SaveAsync(options, other, Request("en", "System", null));
            Check(otherPreference is not null, "SQL-16 second traveler setup");
            await ExpectConflictAsync(options, other,
                Request("en", "Dark", (await ReadAsync(options, owner)).UpdatedAtUtc));
            Check((await ReadAsync(options, other)).UpdatedAtUtc == otherPreference!.UpdatedAtUtc,
                "SQL-17 another traveler's version cannot mutate owner's record");

            await CheckControllerAsync(options, owner, createdVersion);
            Console.WriteLine("SQL VERIFICATION COMPLETE — all named assertions passed.");
        }
        finally
        {
            if (created)
            {
                SqlConnection.ClearAllPools();
                await ExecuteMasterAsync(master.ConnectionString,
                    "ALTER DATABASE [" + name + "] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; " +
                    "DROP DATABASE [" + name + "];");
                await using var verify = new SqlConnection(master.ConnectionString);
                await verify.OpenAsync();
                await using var cmd = new SqlCommand(
                    "SELECT COUNT(*) FROM sys.databases WHERE name = @name", verify);
                cmd.Parameters.AddWithValue("@name", name);
                var count = (int)(await cmd.ExecuteScalarAsync() ?? -1);
                Check(count == 0, "SQL-19 ephemeral database removed and cleanup verified");
            }
        }
    }

    private static async Task CheckControllerAsync(
        DbContextOptions<AppDbContext> options, Guid owner, DateTimeOffset stale)
    {
        await using var db = new AppDbContext(options);
        var settings = new UserPreferenceService(new UserPreferenceRepository(db));
        using var services = new ServiceCollection().AddLogging().AddControllers().Services.BuildServiceProvider();
        var context = new DefaultHttpContext { RequestServices = services };
        context.User = new ClaimsPrincipal(new ClaimsIdentity(new[]
        {
            new Claim(AuthConstants.JwtClaims.Subject, owner.ToString("D")),
            new Claim(ClaimTypes.Role, AuthConstants.Roles.Traveler)
        }, "CI-verified-identity"));

        var controller = new HomeProfileSettingsController(
            null!, null!, settings, null!, null!, null!)
        {
            ControllerContext = new ControllerContext { HttpContext = context }
        };
        var response = await controller.UpdatePreferences(Request("fr", "Light", stale), default);
        Check(response is ObjectResult { StatusCode: StatusCodes.Status409Conflict },
            "SQL-18 controller maps stale preference conflict to status 409");
        // This directly verifies controller behavior; it is not a hosted HTTP routing test.
    }

    private static async Task WaitForSqlAsync(string master)
    {
        for (int attempt = 0; attempt < 45; attempt++)
        {
            try
            {
                await using var conn = new SqlConnection(master);
                await conn.OpenAsync();
                return;
            }
            catch (SqlException) when (attempt < 44)
            {
                await Task.Delay(TimeSpan.FromSeconds(2));
            }
        }
        throw new InvalidOperationException("SQL service did not become ready.");
    }

    private static async Task ExecuteMasterAsync(string master, string sql)
    {
        await using var conn = new SqlConnection(master);
        await conn.OpenAsync();
        await using var cmd = new SqlCommand(sql, conn) { CommandTimeout = 90 };
        await cmd.ExecuteNonQueryAsync();
    }

    private static async Task<Guid> AddUserAsync(
        DbContextOptions<AppDbContext> options, UserRole role, bool active)
    {
        var id = Guid.NewGuid();
        await using var db = new AppDbContext(options);
        db.Users.Add(new User
        {
            UserId = id,
            FullName = "CI Verification Traveler",
            Email = "rasath-ci-" + id.ToString("N") + "@example.invalid",
            Role = role,
            IsActive = active,
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
        return id;
    }

    private static async Task<UserPreferenceResponse?> SaveAsync(
        DbContextOptions<AppDbContext> options,
        Guid id, UpdateUserPreferenceRequest request)
    {
        await using var db = new AppDbContext(options);
        return await new UserPreferenceRepository(db).SavePreferencesAsync(id, request);
    }

    private static async Task<UserPreference> ReadAsync(
        DbContextOptions<AppDbContext> options, Guid id)
    {
        await using var db = new AppDbContext(options);
        return await db.UserPreferences.AsNoTracking().SingleAsync(p => p.UserId == id);
    }

    private static async Task ExpectConflictAsync(
        DbContextOptions<AppDbContext> options, Guid id, UpdateUserPreferenceRequest request)
    {
        try { await SaveAsync(options, id, request); }
        catch (ProfileConflictException) { return; }
        throw new InvalidOperationException("Expected ProfileConflictException was not thrown.");
    }

    private static async Task<Exception?> AttemptAsync(
        DbContextOptions<AppDbContext> options, Guid id, UpdateUserPreferenceRequest request)
    {
        try { await SaveAsync(options, id, request); return null; }
        catch (Exception ex) { return ex; }
    }

    private static async Task<UserPreferenceResponse?> ToggleHelpingModeAsync(
        DbContextOptions<AppDbContext> options, Guid id, bool enabled)
    {
        await using var db = new AppDbContext(options);
        await db.UserPreferences.Where(p => p.UserId == id)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.HelpingModeEnabled, enabled));
        var row = await db.UserPreferences.AsNoTracking().SingleAsync(p => p.UserId == id);
        return new UserPreferenceResponse
        {
            PreferredLanguageCode = row.LanguageCode,
            Theme = row.ThemeMode,
            UpdatedAtUtc = row.UpdatedAtUtc
        };
    }
}
