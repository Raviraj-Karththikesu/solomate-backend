using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Interfaces.Repositories.Authentication;
using Solo_Mate_backend.Interfaces.Services.Authentication;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Repositories.Authentication;
using Solo_Mate_backend.Services.Authentication;

namespace SoloMate.Jwt.ComponentTests;

// Run with dotnet run --project tests/SoloMate.Jwt.ComponentTests -c Release.
internal static class Program
{
    private const string Issuer = "component-issuer";
    private const string Audience = "component-api";
    private static int passed;

    private static void Check(bool condition, string name)
    {
        if (!condition)
            throw new InvalidOperationException($"FAILED: {name}");
        passed++;
        Console.WriteLine($"PASS {name}");
    }

    private static void Rejects<TException>(Action action, string name) where TException : Exception
    {
        try { action(); }
        catch (TException) { Check(true, name); return; }
        Check(false, name);
    }

    private static IConfiguration Settings(string? key, string? issuer = Issuer, string? audience = Audience,
        bool overrideKeyInMemory = false)
    {
        var prefix = "SOLOMATE_COMPONENT_" + Guid.NewGuid().ToString("N") + "_";
        var variable = prefix + "Jwt__SigningKey";
        Environment.SetEnvironmentVariable(variable, key);
        try
        {
            var builder = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Issuer"] = issuer, ["Jwt:Audience"] = audience
            }).AddEnvironmentVariables(prefix);
            if (overrideKeyInMemory)
                builder.AddInMemoryCollection(new Dictionary<string, string?> { ["Jwt:SigningKey"] = key });
            return builder.Build();
        }
        finally { Environment.SetEnvironmentVariable(variable, null); }
    }

    public static async Task Main()
    {
        var encoded = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
        TestConfiguration(encoded);
        await TestBaselineAuthorization();

        var fixture = new EligibilityFixture();
        var account = fixture.Account;
        fixture.Users.Add(account);
        var clock = new FixedClock(DateTimeOffset.FromUnixTimeSeconds(DateTimeOffset.UtcNow.ToUnixTimeSeconds()));
        var family = Guid.NewGuid();
        var current = new RefreshSession
        {
            UserId = account.UserId, TokenFamilyId = family, ExpiresAt = clock.GetUtcNow().UtcDateTime.AddDays(7)
        };
        fixture.Sessions.Add(current);
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(clock);
        services.AddSingleton<IRefreshSessionRepository>(fixture);
        services.AddJwtSecurityFoundation(Settings(encoded));
        using var provider = services.BuildServiceProvider(validateScopes: true);
        using var scope = provider.CreateScope();
        var signer = scope.ServiceProvider.GetRequiredService<IJwtTokenService>();
        var bearer = provider.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>().Get("Bearer");
        Check(bearer.TokenValidationParameters.ClockSkew == TimeSpan.FromSeconds(30), "exactly 30 seconds of JWT clock skew");
        Check(scope.ServiceProvider.GetService<IAuthService>() is null, "incomplete AuthService stays unregistered");

        using var cancellation = new CancellationTokenSource();
        async Task<AuthenticateResult> Authenticate(string token)
        {
            using var request = provider.CreateScope();
            var context = new DefaultHttpContext
            {
                RequestServices = request.ServiceProvider, RequestAborted = cancellation.Token
            };
            context.Request.Headers.Authorization = "Bearer " + token;
            return await context.AuthenticateAsync();
        }

        foreach (var (role, canonical) in new[]
        {
            (UserRole.Traveler, "TRAVELER"), (UserRole.SystemAdministrator, "SYSTEM_ADMINISTRATOR"),
            (UserRole.ServiceProvider, "SERVICE_PROVIDER")
        })
        {
            account.Role = role;
            var (token, expiresAt) = signer.GenerateAccessToken(account, family);
            var jwt = new JsonWebToken(token);
            Check(jwt.Alg == "HS256" && jwt.Issuer == Issuer && jwt.Audiences.Single() == Audience,
                $"{role} signing contract");
            Check(jwt.IssuedAt == clock.GetUtcNow().UtcDateTime && jwt.ValidTo == expiresAt &&
                expiresAt == jwt.IssuedAt.AddMinutes(15), $"{role} UTC lifetime");
            Check(jwt.Subject == account.UserId.ToString() && jwt.GetPayloadValue<string>("sid") == family.ToString()
                && Guid.TryParse(jwt.Id, out var jti) && jti != Guid.Empty, $"{role} identity claims");
            Check(new JsonWebToken(signer.GenerateAccessToken(account, family).AccessToken).Id != jwt.Id,
                $"{role} fresh jti");
            var result = await Authenticate(token);
            Check(result.Succeeded && result.Principal!.IsInRole(canonical) &&
                result.Principal.Identity!.Name == account.UserId.ToString(), $"{role} bearer principal");
        }
        Check(fixture.LastCancellation == cancellation.Token, "request cancellation forwarded");
        account.Role = UserRole.Traveler;
        TestInvalidIssuance(signer, family);
        var access = signer.GenerateAccessToken(account, family).AccessToken;
        await TestInvalidTokens(access, encoded, Authenticate, fixture, clock);
        await TestEligibility(access, family, current, fixture, clock, Authenticate);
        TestSqlTranslation(account, current, clock);
        Console.WriteLine($"{passed} component checks passed.");
        await SessionWorkflowTests.RunAsync(Settings(encoded));
    }

    private static void TestConfiguration(string encoded)
    {
        foreach (var (name, configuration) in new[]
        {
            ("missing issuer", Settings(encoded, issuer: null)),
            ("blank audience", Settings(encoded, audience: " ")),
            ("missing signing key", Settings(null)),
            ("invalid Base64", Settings("!")),
            ("short signing key", Settings(Convert.ToBase64String(RandomNumberGenerator.GetBytes(31)))),
            ("constant signing key", Settings(Convert.ToBase64String(new byte[32]))),
            ("noncanonical Base64", Settings(encoded + " ")),
            ("unapproved secret override", Settings(encoded, overrideKeyInMemory: true))
        })
            Rejects<InvalidOperationException>(() => new ServiceCollection().AddJwtSecurityFoundation(configuration), name);

        Check(JwtSettings.Load(Settings(Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))))
            .SigningKey.KeySize == 256, "32-byte minimum accepted");
    }

    private static async Task TestBaselineAuthorization()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddAuthorization();
        using var provider = services.BuildServiceProvider();
        var policy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();
        var anonymous = new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity());
        var result = await provider.GetRequiredService<IAuthorizationService>().AuthorizeAsync(anonymous, null, policy);
        Check(!result.Succeeded && provider.GetService<IJwtTokenService>() is null,
            "without opt-in an anonymous principal fails protected authorization");
    }

    private static void TestInvalidIssuance(IJwtTokenService signer, Guid family)
    {
        foreach (var (name, user) in new[]
        {
            ("empty subject", new User { UserId = Guid.Empty, IsEmailVerified = true }),
            ("unsupported role", new User { Role = (UserRole)0, IsEmailVerified = true }),
            ("inactive user", new User { IsActive = false, IsEmailVerified = true }),
            ("unverified user", new User { IsEmailVerified = false })
        })
            Rejects<AuthServiceException>(() => signer.GenerateAccessToken(user, family), $"issuance rejects {name}");
        Rejects<AuthServiceException>(() => signer.GenerateAccessToken(new User { IsEmailVerified = true },
            Guid.Empty), "issuance rejects empty family");
    }

    private static async Task TestInvalidTokens(string access, string encoded,
        Func<string, Task<AuthenticateResult>> authenticate, EligibilityFixture fixture, TimeProvider clock)
    {
        var calls = fixture.Calls;
        var payload = Base64UrlEncoder.Decode(new JsonWebToken(access).EncodedPayload);
        var key = new SymmetricSecurityKey(Convert.FromBase64String(encoded));
        var handler = new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false };
        string Sign(string json, string algorithm = SecurityAlgorithms.HmacSha256, SecurityKey? other = null) =>
            handler.CreateToken(json, new SigningCredentials(other ?? key, algorithm));
        string Change(Action<JsonObject> edit)
        {
            var body = JsonNode.Parse(payload)!.AsObject();
            edit(body);
            return Sign(body.ToJsonString());
        }
        async Task Reject(string token, string name) =>
            Check(!(await authenticate(token)).Succeeded, name);

        await Reject("malformed", "malformed bearer");
        await Reject(Sign(payload, other: new SymmetricSecurityKey(RandomNumberGenerator.GetBytes(64))), "wrong key");
        await Reject(Sign(payload, SecurityAlgorithms.HmacSha384), "wrong algorithm");
        await Reject(handler.CreateToken(payload), "unsigned token");
        await Reject(Change(body => body["iss"] = "other"), "wrong issuer");
        await Reject(Change(body => body["aud"] = Audience + "/"), "wrong audience");
        foreach (var name in new[] { "sub", "sid", "role", "jti", "iat", "iss", "aud", "exp" })
        {
            await Reject(Change(body => body.Remove(name)), $"missing {name}");
            var value = JsonNode.Parse(payload)![name]!.ToJsonString();
            var duplicate = payload[..^1] + ",\"" + name + "\":" + value + "}";
            await Reject(Sign(duplicate), $"duplicate {name} JSON member");
        }
        await Reject(Change(body => body["role"] = new JsonArray("TRAVELER", "SYSTEM_ADMINISTRATOR")),
            "ambiguous role array");
        await Reject(Change(body => body["sid"] = new JsonArray(body["sid"]!.DeepClone())), "array-shaped sid");
        await Reject(Change(body => body["sub"] = "bad-id"), "malformed subject");
        await Reject(Change(body => body["sid"] = Guid.Empty.ToString()), "empty family");
        await Reject(Change(body => body["jti"] = 123), "invalid jti type");
        await Reject(Change(body => body["role"] = "Traveler"), "noncanonical role");
        await Reject(Change(body => body["ROLE"] = "TRAVELER"), "case-ambiguous role");
        await Reject(Change(body => body[System.Security.Claims.ClaimTypes.NameIdentifier] = Guid.NewGuid().ToString()),
            "ambiguous subject alias");

        var now = clock.GetUtcNow().ToUnixTimeSeconds();
        string WithLifetime(long start, long end) => Change(body =>
        {
            body["iat"] = start;
            body["nbf"] = start;
            body["exp"] = end;
        });
        await Reject(WithLifetime(now - 935, now - 35), "expiry beyond skew");
        await Reject(WithLifetime(now + 60, now + 960), "not-before beyond skew");
        Check(fixture.Calls == calls, "invalid tokens rejected before eligibility lookup");
        Check((await authenticate(WithLifetime(now - 905, now - 5))).Succeeded, "expiry within skew");
        Check((await authenticate(WithLifetime(now + 10, now + 910))).Succeeded, "not-before within skew");
    }

    private static async Task TestEligibility(string access, Guid family, RefreshSession current,
        EligibilityFixture fixture, TimeProvider clock, Func<string, Task<AuthenticateResult>> authenticate)
    {
        var account = fixture.Account;
        async Task CheckAccess(bool expected, string name) => Check((await authenticate(access)).Succeeded == expected, name);
        var now = clock.GetUtcNow().UtcDateTime;
        fixture.Sessions.Add(new RefreshSession
        {
            UserId = account.UserId, TokenFamilyId = family, ExpiresAt = current.ExpiresAt,
            RevokedAt = now, ReplacedBySessionId = current.SessionId
        });
        await CheckAccess(true, "rotated predecessor with live successor");
        current.RevokedAt = now;
        await CheckAccess(false, "revoked family");
        current.RevokedAt = null;
        current.ReplacedBySessionId = Guid.NewGuid();
        await CheckAccess(false, "replaced session is ineligible");
        current.ReplacedBySessionId = null;
        current.ExpiresAt = now;
        await CheckAccess(false, "absolute family expiry has no skew");
        current.ExpiresAt = now.AddDays(1);
        current.TokenFamilyId = Guid.NewGuid();
        await CheckAccess(false, "other family cannot authorize");
        current.TokenFamilyId = family;
        current.UserId = Guid.NewGuid();
        await CheckAccess(false, "other user's family cannot authorize");
        current.UserId = account.UserId;
        account.IsActive = false;
        await CheckAccess(false, "disabled after issue");
        account.IsActive = true;
        account.IsEmailVerified = false;
        await CheckAccess(false, "verification withdrawn after issue");
        account.IsEmailVerified = true;
        account.Role = UserRole.SystemAdministrator;
        await CheckAccess(false, "role changed after issue");
        account.Role = UserRole.Traveler;
        fixture.Users.Clear();
        await CheckAccess(false, "deleted account");
        fixture.Users.Add(account);
        fixture.Unavailable = true;
        await CheckAccess(false, "eligibility store failure");
    }

    private static void TestSqlTranslation(User user, RefreshSession session, TimeProvider clock)
    {
        // ToQueryString translates without opening a connection.
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer().Options;
        using var db = new AppDbContext(options);
        var sql = RefreshSessionRepository.EligibleSessions(db.Users, db.RefreshSessions,
            user.UserId, session.TokenFamilyId, user.Role, clock.GetUtcNow().UtcDateTime).ToQueryString();
        Check(new[] { "JOIN", "IsActive", "IsEmailVerified", "Role", "TokenFamilyId", "RevokedAt",
            "ReplacedBySessionId", "ExpiresAt" }.All(sql.Contains), "SQL Server translates eligibility query offline");
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
