
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Data.Common;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Interfaces.Services.Authentication;
using Solo_Mate_backend.Services.Authentication;

namespace SoloMate.Jwt.SqlServerTests;

internal static class HttpSecuritySuite
{
    internal static async Task<int> RunAsync()
    {
        const string catalog =
            "SoloMate_Raviraj_JwtIntegration_697e996";

        var connectionString = new SqlConnectionStringBuilder
        {
            DataSource = @"(localdb)\MSSQLLocalDB",
            InitialCatalog = catalog,
            IntegratedSecurity = true,
            TrustServerCertificate = true,
            Pooling = false,
            ConnectRetryCount = 0
        }.ConnectionString;

        string server;
        int databaseId;

        // Verify the existing dedicated database.
        using (var connection =
               new SqlConnection(connectionString))
        {
            await connection.OpenAsync();

            using var command = connection.CreateCommand();

            command.CommandText = """
                SELECT
                    CONVERT(int, SERVERPROPERTY('IsLocalDB')),
                    CONVERT(nvarchar(128),
                        SERVERPROPERTY('ServerName')),
                    DB_NAME(),
                    CONVERT(int, DB_ID())
                """;

            using var reader =
                await command.ExecuteReaderAsync();

            if (!await reader.ReadAsync() ||
                reader.GetInt32(0) != 1 ||
                reader.GetString(2) != catalog)
            {
                throw new InvalidOperationException(
                    "Unexpected test database.");
            }

            server = reader.GetString(1);
            databaseId = reader.GetInt32(3);
        }

        var target = new TestDatabase(server, databaseId);

        using (var connection = target.Open())
        using (var db = new AppDbContext(
            new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlServer(connection).Options))
        {
            var expected = new[]
            {
                "20261120103807_InitialSharedFoundation",
                "20261121043600_ProfileSettingsFoundation",
                "20261122044611_ConnectMeCoreFoundation",
                "20261122052525_ReportingAdminFoundation",
                "20261122060726_ServiceProviderFoundation",
                "20261122072649_NotificationsFoundation"
            };

            var applied =
                await db.Database.GetAppliedMigrationsAsync();

            if (!applied.SequenceEqual(expected) ||
                !db.Database.GetMigrations().SequenceEqual(expected))
            {
                throw new InvalidOperationException(
                    "Unexpected migration inventory.");
            }
        }

        Console.WriteLine(
            $"Verified database: {catalog}, ID {databaseId}");

        var builder = WebApplication.CreateBuilder(
            new WebApplicationOptions
            {
                Args = Array.Empty<string>(),
                EnvironmentName = "Development"
            });

        // Test host only: bind to localhost.
        builder.Configuration.Sources.Clear();
        builder.Logging.ClearProviders();

        builder.WebHost.ConfigureKestrel(options =>
        {
            options.Listen(IPAddress.Loopback, 0);
        });

        var failureProbe = new DatabaseFailureProbe();

        builder.Services.AddScoped(_ => target.Open());

        builder.Services.AddDbContext<AppDbContext>(
            (sp, options) =>
                options.UseSqlServer(
                    sp.GetRequiredService<SqlConnection>())
                    .AddInterceptors(failureProbe));

        // Temporary, isolated signing key.
        var prefix =
            "SOLOMATE_HTTP_TEST_" +
            Guid.NewGuid().ToString("N") + "_";

        var keyName = prefix + "Jwt__SigningKey";

        Environment.SetEnvironmentVariable(
            keyName,
            Convert.ToBase64String(
                RandomNumberGenerator.GetBytes(32)));

        try
        {
            var config = new ConfigurationBuilder()
                .AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["Jwt:Issuer"] =
                            "solomate-http-integration",
                        ["Jwt:Audience"] =
                            "solomate-http-test-api"
                    })
                .AddEnvironmentVariables(prefix)
                .Build();

            builder.Services.AddJwtSecurityFoundation(config);
        }
        finally
        {
            Environment.SetEnvironmentVariable(keyName, null);
        }

        builder.Services.AddAuthorization();

        await using var app = builder.Build();

        app.UseAuthentication();
        app.UseAuthorization();

        // These routes exist ONLY in the test executable.
        app.MapGet("/test/identity",
            (IAuthRequestContext context) =>
                Results.Ok(new
                {
                    UserId =
                        context.GetAuthenticatedUserId(),
                    FamilyId =
                        context.GetAuthenticatedSessionFamilyId()
                }))
            .RequireAuthorization();

        app.MapGet("/test/traveler",
                () => Results.Ok())
            .RequireAuthorization(
                policy => policy.RequireRole("TRAVELER"));

        app.MapGet("/test/admin",
                () => Results.Ok())
            .RequireAuthorization(
                policy => policy.RequireRole(
                    "SYSTEM_ADMINISTRATOR"));

        app.MapGet("/test/provider",
                () => Results.Ok())
            .RequireAuthorization(
                policy => policy.RequireRole(
                    "SERVICE_PROVIDER"));

        await app.StartAsync();

        try
        {
            using var client = new HttpClient(
                new SocketsHttpHandler
                {
                    UseProxy = false,
                    AllowAutoRedirect = false
                })
            {
                BaseAddress = new Uri(app.Urls.Single()),
                Timeout = TimeSpan.FromSeconds(30)
            };

            var passed = 0;

            async Task<(Guid UserId, Guid FamilyId, string Token)>
                Seed(UserRole role,
                     bool expiredToken = false,
                     bool expiredFamily = false)
            {
                await using var scope =
                    app.Services.CreateAsyncScope();

                var services = scope.ServiceProvider;

                var db =
                    services.GetRequiredService<AppDbContext>();

                var now = DateTime.UtcNow;

                var user = new User
                {
                    FullName = "HTTP integration fixture",
                    Email = $"http-{Guid.NewGuid():N}@example.invalid",
                    IsActive = true,
                    IsEmailVerified = true,
                    Role = role
                };

                db.Users.Add(user);
                await db.SaveChangesAsync();

                var session = new RefreshSession
                {
                    UserId = user.UserId,
                    TokenFamilyId = Guid.NewGuid(),
                    TokenHash =
                        RandomNumberGenerator.GetBytes(32),
                    CreatedAt = expiredFamily
                        ? now.AddDays(-7).AddMinutes(-1)
                        : now,
                    ExpiresAt = expiredFamily
                        ? now.AddMinutes(-1)
                        : now.AddDays(7)
                };

                db.RefreshSessions.Add(session);
                await db.SaveChangesAsync();

                var signer = expiredToken
                    ? new JwtTokenService(
                        services.GetRequiredService<JwtSettings>(),
                        new FixedClock(
                            DateTimeOffset.UtcNow.AddMinutes(-20)))
                    : services.GetRequiredService<IJwtTokenService>();

                var token = signer.GenerateAccessToken(
                    user, session.TokenFamilyId);

                return (
                    user.UserId,
                    session.TokenFamilyId,
                    token.AccessToken);
            }

            async Task Expect(
                string label,
                string path,
                string? token,
                HttpStatusCode expected)
            {
                using var request =
                    new HttpRequestMessage(HttpMethod.Get, path);

                if (token is not null)
                {
                    request.Headers.Authorization =
                        new AuthenticationHeaderValue(
                            "Bearer", token);
                }

                using var response =
                    await client.SendAsync(request);

                if (response.StatusCode != expected)
                {
                    throw new AssertionFailure(
                        $"{label}: expected {(int)expected}, " +
                        $"received {(int)response.StatusCode}");
                }

                if (expected == HttpStatusCode.Unauthorized &&
                    !response.Headers.WwwAuthenticate.Any(
                        value => value.Scheme == "Bearer"))
                {
                    throw new AssertionFailure(
                        "Missing bearer challenge.");
                }

                passed++;

                Console.WriteLine(
                    $"PASS {label} — HTTP {(int)expected}");
            }

            async Task ChangeUser(
                Guid id, Action<User> change)
            {
                await using var scope =
                    app.Services.CreateAsyncScope();

                var db = scope.ServiceProvider
                    .GetRequiredService<AppDbContext>();

                var user = await db.Users.SingleAsync(
                    item => item.UserId == id);

                change(user);
                await db.SaveChangesAsync();
            }

            var traveler = await Seed(UserRole.Traveler);
            var admin = await Seed(UserRole.SystemAdministrator);
            var provider = await Seed(UserRole.ServiceProvider);

            var expired = await Seed(
                UserRole.Traveler, expiredToken: true);

            var expiredFamily = await Seed(
                UserRole.Traveler, expiredFamily: true);

            await Expect("Missing token",
                "/test/identity", null,
                HttpStatusCode.Unauthorized);

            await Expect("Malformed token",
                "/test/identity", "invalid-token",
                HttpStatusCode.Unauthorized);

            var parts = traveler.Token.Split('.');
            parts[2] =
                (parts[2][0] == 'A' ? "B" : "A") +
                parts[2][1..];

            await Expect("Tampered signature",
                "/test/identity",
                string.Join(".", parts),
                HttpStatusCode.Unauthorized);

            await Expect("Expired access token",
                "/test/identity", expired.Token,
                HttpStatusCode.Unauthorized);

            // Verify trusted identity extraction over HTTP.
            using (var request = new HttpRequestMessage(
                HttpMethod.Get, "/test/identity"))
            {
                request.Headers.Authorization =
                    new AuthenticationHeaderValue(
                        "Bearer", traveler.Token);

                using var response =
                    await client.SendAsync(request);

                if (response.StatusCode != HttpStatusCode.OK)
                    throw new AssertionFailure(
                        "Valid identity request failed.");

                using var json =
                    System.Text.Json.JsonDocument.Parse(
                        await response.Content.ReadAsStringAsync());

                if (json.RootElement
                        .GetProperty("userId").GetGuid()
                        != traveler.UserId ||
                    json.RootElement
                        .GetProperty("familyId").GetGuid()
                        != traveler.FamilyId)
                {
                    throw new AssertionFailure(
                        "Trusted identity mismatch.");
                }

                passed++;
                Console.WriteLine(
                    "PASS Trusted sub and sid — HTTP 200");
            }

            await Expect("Traveler access",
                "/test/traveler", traveler.Token,
                HttpStatusCode.OK);

            await Expect("Traveler denied admin access",
                "/test/admin", traveler.Token,
                HttpStatusCode.Forbidden);

            await Expect("Administrator access",
                "/test/admin", admin.Token,
                HttpStatusCode.OK);

            await Expect("Provider denied admin access",
                "/test/admin", provider.Token,
                HttpStatusCode.Forbidden);

            await Expect("Provider access",
                "/test/provider", provider.Token,
                HttpStatusCode.OK);

            // Revoke a session family in SQL Server.
            await using (var scope =
                app.Services.CreateAsyncScope())
            {
                var db = scope.ServiceProvider
                    .GetRequiredService<AppDbContext>();

                var session =
                    await db.RefreshSessions.SingleAsync(
                        item =>
                            item.UserId == traveler.UserId &&
                            item.TokenFamilyId == traveler.FamilyId);

                session.RevokedAt = DateTime.UtcNow;
                await db.SaveChangesAsync();
            }

            await Expect("Revoked family",
                "/test/identity", traveler.Token,
                HttpStatusCode.Unauthorized);

            await Expect("Other account remains authorized",
                "/test/admin", admin.Token,
                HttpStatusCode.OK);

            var inactive = await Seed(UserRole.Traveler);

            await ChangeUser(inactive.UserId,
                user => user.IsActive = false);

            await Expect("Account disabled after issue",
                "/test/identity", inactive.Token,
                HttpStatusCode.Unauthorized);

            var unverified = await Seed(UserRole.Traveler);

            await ChangeUser(unverified.UserId,
                user => user.IsEmailVerified = false);

            await Expect("Email verification withdrawn",
                "/test/identity", unverified.Token,
                HttpStatusCode.Unauthorized);

            var changedRole = await Seed(UserRole.Traveler);

            await ChangeUser(changedRole.UserId,
                user => user.Role =
                    UserRole.ServiceProvider);

            await Expect("Account role changed",
                "/test/identity", changedRole.Token,
                HttpStatusCode.Unauthorized);

            await Expect("Absolute family expiry",
                "/test/identity", expiredFamily.Token,
                HttpStatusCode.Unauthorized);

            // Inject a controlled EF query failure.
            // This is not a real SQL Server outage.
            failureProbe.RejectReads = true;

            try
            {
                await Expect("Eligibility query failure",
                    "/test/admin", admin.Token,
                    HttpStatusCode.Unauthorized);
            }
            finally
            {
                failureProbe.RejectReads = false;
            }

            await Expect("Access after query recovery",
                "/test/admin", admin.Token,
                HttpStatusCode.OK);

            Console.WriteLine(
                $"HTTP security integration: {passed} passed, 0 failed.");

            return 0;
        }
        finally
        {
            await app.StopAsync();
        }
    }

    private sealed class FixedClock(
        DateTimeOffset value) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => value;
    }

    private sealed class DatabaseFailureProbe
        : DbCommandInterceptor
    {
        internal volatile bool RejectReads;

        public override ValueTask<
            InterceptionResult<DbDataReader>>
            ReaderExecutingAsync(
                DbCommand command,
                CommandEventData eventData,
                InterceptionResult<DbDataReader> result,
                CancellationToken cancellationToken = default)
        {
            if (RejectReads)
            {
                throw new InvalidOperationException(
                    "Controlled eligibility query failure.");
            }

            return base.ReaderExecutingAsync(
                command, eventData, result, cancellationToken);
        }
    }
}
