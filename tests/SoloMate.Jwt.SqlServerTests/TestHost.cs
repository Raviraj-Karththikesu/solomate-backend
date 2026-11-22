using System.Net;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.DTOs.Authentication;
using Solo_Mate_backend.Interfaces.Services.Authentication;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Services.Authentication;

namespace SoloMate.Jwt.SqlServerTests;

internal sealed class TestHost : IDisposable
{
    private readonly ServiceProvider provider;
    internal string Password { get; } = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    internal string NewPassword { get; } = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    private readonly string passwordHash;

    internal TestHost(TestDatabase target)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped(_ => target.Open());
        services.AddScoped<SaveProbe>();
        services.AddScoped<TransactionProbe>();
        services.AddDbContext<AppDbContext>((sp, options) => options.UseSqlServer(sp.GetRequiredService<SqlConnection>())
            .AddInterceptors(sp.GetRequiredService<SaveProbe>(), sp.GetRequiredService<TransactionProbe>()));
        services.AddScoped<IHttpContextAccessor, RequestAccessor>();
        var prefix = "SOLOMATE_TEST_" + Guid.NewGuid().ToString("N") + "_";
        Environment.SetEnvironmentVariable(prefix + "Jwt__SigningKey", Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));
        try
        {
            var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Issuer"] = "integration-issuer", ["Jwt:Audience"] = "integration-api"
            }).AddEnvironmentVariables(prefix).Build();
            services.AddJwtSecurityFoundation(config);
        }
        finally { Environment.SetEnvironmentVariable(prefix + "Jwt__SigningKey", null); }

        services.AddScoped<SigningProbe>();
        services.AddScoped<IJwtTokenService>(sp => sp.GetRequiredService<SigningProbe>());
        services.AddScoped<AuthService>();
        services.AddSingleton<IOtpSecurityService>(new OtpSecurityService(RandomNumberGenerator.GetBytes(32), AuthSecurityPolicy.OtpLength));
        services.AddSingleton<ICommonPasswordChecker>(new CommonPasswordChecker(["blocked-in-fixture"]));
        services.AddSingleton<ICompromisedPasswordChecker>(new FixturePasswordCheck(NewPassword));
        services.AddScoped<IPasswordPolicyService, PasswordPolicyService>();
        services.AddScoped<IAuthEmailService, AuthEmailService>();
        services.AddSingleton<IEmailDeliveryService, ExternalStub>();
        services.AddSingleton<IGoogleTokenValidator, ExternalStub>();
        services.AddSingleton(new AuthRateLimitOptions
        {
            Rules = (from op in Enum.GetValues<AuthRateLimitOperation>()
                     from dim in Enum.GetValues<AuthRateLimitDimension>()
                     select new AuthRateLimitRule { Operation = op, Dimension = dim, PermitLimit = 1000,
                         Window = TimeSpan.FromMinutes(1) }).ToArray()
        });
        services.AddSingleton<IAuthRateLimiter, AuthRateLimiter>();
        provider = services.BuildServiceProvider(validateScopes: true);
        passwordHash = provider.GetRequiredService<IPasswordHasher>().HashPassword(Password);
    }

    internal Request Open() => new(provider.CreateScope());

    internal async Task<User> Seed(string label, bool active = true, bool verified = true)
    {
        using var r = Open();
        var user = new User { Email = label + "@example.invalid", FullName = "Integration fixture",
            PasswordHash = passwordHash, IsActive = active, IsEmailVerified = verified };
        r.Db.Users.Add(user);
        await r.Db.SaveChangesAsync();
        return user;
    }

    internal async Task<ResetPasswordRequestDto> ResetGrant(User user)
    {
        using var r = Open();
        var tokens = r.Services.GetRequiredService<ITokenSecurityService>();
        var raw = tokens.GeneratePasswordResetToken();
        r.Db.PasswordResetTokens.Add(new PasswordResetToken { UserId = user.UserId, TokenHash = tokens.HashToken(raw),
            Purpose = AuthConstants.Purposes.PasswordReset, ExpiresAt = DateTime.UtcNow.AddMinutes(10) });
        await r.Db.SaveChangesAsync();
        return new ResetPasswordRequestDto { ResetToken = raw, NewPassword = NewPassword, ConfirmPassword = NewPassword };
    }

    internal async Task<AuthResponseDto> Login(User user)
    {
        using var r = Open();
        return await r.Login(user, Password);
    }

    internal async Task<bool> Bearer(string token)
    {
        using var r = Open();
        return await r.Authenticate(token);
    }

    internal async Task<(RefreshSession[] Rows, string[] Events, User User)> Snapshot(User user)
    {
        using var r = Open();
        var id = user.UserId;
        return (await r.Db.RefreshSessions.AsNoTracking().Where(s => s.UserId == id).ToArrayAsync(),
            await r.Db.AuthAuditEvents.Where(e => e.UserId == id).Select(e => e.EventType).ToArrayAsync(),
            await r.Db.Users.AsNoTracking().SingleAsync(u => u.UserId == id));
    }

    public void Dispose() => provider.Dispose();

    private sealed class RequestAccessor : IHttpContextAccessor
    {
        public HttpContext? HttpContext { get; set; }
    }

    private sealed class FixturePasswordCheck(string allowed) : ICompromisedPasswordChecker
    {
        public Task<CompromisedPasswordStatus> CheckAsync(string password, CancellationToken ct) =>
            Task.FromResult(password == allowed ? CompromisedPasswordStatus.NotFound : CompromisedPasswordStatus.Unavailable);
    }

    private sealed class ExternalStub : IEmailDeliveryService, IGoogleTokenValidator
    {
        public Task SendAsync(EmailDeliveryMessage message, CancellationToken ct) => Task.CompletedTask;
        public Task<GoogleIdentityResult?> ValidateAsync(string token, CancellationToken ct) => throw new NotSupportedException();
    }
}

internal sealed class Request : IDisposable
{
    private readonly IServiceScope scope;
    private readonly DefaultHttpContext context;
    internal Request(IServiceScope scope)
    {
        this.scope = scope;
        context = new DefaultHttpContext { RequestServices = Services };
        context.Connection.RemoteIpAddress = IPAddress.Loopback;
        Services.GetRequiredService<IHttpContextAccessor>().HttpContext = context;
    }

    internal IServiceProvider Services => scope.ServiceProvider;
    internal AppDbContext Db => Services.GetRequiredService<AppDbContext>();
    internal AuthService Auth => Services.GetRequiredService<AuthService>();
    internal SaveProbe Save => Services.GetRequiredService<SaveProbe>();
    internal TransactionProbe Tx => Services.GetRequiredService<TransactionProbe>();
    internal SigningProbe Sign => Services.GetRequiredService<SigningProbe>();
    internal int Spid => Services.GetRequiredService<SqlConnection>().ServerProcessId;
    internal Task<AuthResponseDto> Login(User user, string password) =>
        Auth.LoginAsync(new LoginRequestDto { Email = user.Email, Password = password });
    internal Task<AuthResponseDto> Refresh(AuthResponseDto response) =>
        Auth.RefreshTokenAsync(new RefreshTokenRequestDto { RefreshToken = response.RefreshToken });
    internal Task Logout(Guid actor, string raw) => Auth.LogoutAsync(actor, new LogoutRequestDto { RefreshToken = raw });
    internal async Task<bool> Authenticate(string token)
    {
        context.Request.Headers.Authorization = "Bearer " + token;
        var result = await context.AuthenticateAsync();
        if (result.Succeeded) context.User = result.Principal!;
        return result.Succeeded;
    }

    // Public reset is deliberately disabled. Exercise the actual private transaction, including its retry.
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "ResetPasswordInternalAsync")]
    internal static extern Task ResetTransaction(AuthService service, ResetPasswordRequestDto request, CancellationToken ct);
    public void Dispose() => scope.Dispose();
}

internal sealed class SigningProbe(JwtSettings settings, TimeProvider clock, AppDbContext db) : IJwtTokenService
{
    private readonly JwtTokenService signer = new(settings, clock);
    internal bool Reject { get; set; }
    internal int Calls { get; private set; }
    public (string AccessToken, DateTime ExpiresAt) GenerateAccessToken(User user, Guid tokenFamilyId)
    {
        Calls++;
        if (db.Database.CurrentTransaction == null) throw new InvalidOperationException("Expected SQL transaction.");
        if (Reject) throw new InvalidOperationException("Signing test fault.");
        return signer.GenerateAccessToken(user, tokenFamilyId);
    }
}
