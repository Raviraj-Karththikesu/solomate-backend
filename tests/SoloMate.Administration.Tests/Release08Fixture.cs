using System.Net;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.DTOs.Administration;
using Solo_Mate_backend.DTOs.Authentication;
using Solo_Mate_backend.Interfaces.Services;
using Solo_Mate_backend.Interfaces.Services.Authentication;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Services.Administration;
using Solo_Mate_backend.Services.Authentication;

namespace SoloMate.Administration.Tests;

internal sealed class Release08Fixture : IDisposable
{
    private readonly ServiceProvider provider;
    internal string Password { get; } = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    internal string PasswordHash { get; }

    internal Release08Fixture(string? signingKey = null)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        AdminTestHost.AddTestJwt(services, signingKey);
        services.AddAdministration(new AdminReportScope([]), new AccountStatusPolicy(RestorationApproved: false));
        services.AddScoped<Release08SaveProbe>();
        services.AddDbContext<AppDbContext>((sp, options) => options.UseSqlServer(Release08Target.ConnectionString)
            .AddInterceptors(sp.GetRequiredService<Release08SaveProbe>()));
        services.AddScoped<IHttpContextAccessor, RequestAccessor>();
        services.AddScoped<AuthService>();
        services.AddSingleton<IOtpSecurityService>(new OtpSecurityService(RandomNumberGenerator.GetBytes(32), 6));
        services.AddSingleton<ICommonPasswordChecker>(new CommonPasswordChecker(["unavailable-in-fixture"]));
        services.AddSingleton<ICompromisedPasswordChecker, UnusedExternalServices>();
        services.AddScoped<IPasswordPolicyService, PasswordPolicyService>();
        services.AddScoped<IAuthEmailService, AuthEmailService>();
        services.AddSingleton<IEmailDeliveryService, UnusedExternalServices>();
        services.AddSingleton<IGoogleTokenValidator, UnusedExternalServices>();
        services.AddSingleton(new AuthRateLimitOptions
        {
            Rules = (from op in Enum.GetValues<AuthRateLimitOperation>()
                     from dimension in Enum.GetValues<AuthRateLimitDimension>()
                     select new AuthRateLimitRule { Operation = op, Dimension = dimension,
                         PermitLimit = 1000, Window = TimeSpan.FromMinutes(1) }).ToArray()
        });
        services.AddSingleton<IAuthRateLimiter, AuthRateLimiter>();
        provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
        PasswordHash = provider.GetRequiredService<IPasswordHasher>().HashPassword(Password);
    }

    internal async Task<Release08Request> OpenAsync()
    {
        var scope = provider.CreateScope();
        try
        {
            var request = new Release08Request(scope);
            await Release08Target.OpenAsync(request.Db);
            return request;
        }
        catch { scope.Dispose(); throw; }
    }

    public void Dispose() => provider.Dispose();

    private sealed class RequestAccessor : IHttpContextAccessor
    {
        public HttpContext? HttpContext { get; set; }
    }

    private sealed class UnusedExternalServices : IEmailDeliveryService, IGoogleTokenValidator, ICompromisedPasswordChecker
    {
        public Task SendAsync(EmailDeliveryMessage message, CancellationToken ct) => throw new NotSupportedException();
        public Task<GoogleIdentityResult?> ValidateAsync(string token, CancellationToken ct) => throw new NotSupportedException();
        public Task<CompromisedPasswordStatus> CheckAsync(string password, CancellationToken ct) => throw new NotSupportedException();
    }
}

internal sealed class Release08Request : IDisposable
{
    private readonly IServiceScope scope;
    private readonly DefaultHttpContext http;
    internal AppDbContext Db => scope.ServiceProvider.GetRequiredService<AppDbContext>();
    internal Release08SaveProbe Probe => scope.ServiceProvider.GetRequiredService<Release08SaveProbe>();
    private AuthService Auth => scope.ServiceProvider.GetRequiredService<AuthService>();

    internal Release08Request(IServiceScope scope)
    {
        this.scope = scope;
        http = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        http.Connection.RemoteIpAddress = IPAddress.Loopback;
        scope.ServiceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = http;
    }

    internal Task<AuthResponseDto> LoginAsync(User user, string password) =>
        Auth.LoginAsync(new LoginRequestDto { Email = user.Email, Password = password });
    internal Task<AuthResponseDto> RefreshAsync(string token) =>
        Auth.RefreshTokenAsync(new RefreshTokenRequestDto { RefreshToken = token });
    internal async Task<bool> BearerAsync(string token)
    {
        http.Request.Headers.Authorization = "Bearer " + token;
        var result = await http.AuthenticateAsync();
        if (result.Succeeded) http.User = result.Principal!;
        return result.Succeeded;
    }

    internal async Task<UserAdminDto> ChangeAsync(string bearer, Guid id, byte[] version, string status, string reason)
    {
        if (!await BearerAsync(bearer)) throw new InvalidOperationException("Fixture bearer rejected.");
        return await scope.ServiceProvider.GetRequiredService<IAdminAccountStatusService>().ChangeAsync(http.User, id,
            new UserStatusRequest { TargetStatus = status, Reason = reason, ExpectedVersion = version }, default);
    }

    public void Dispose() => scope.Dispose();
}

internal sealed class Release08AuditFault : Exception;

internal sealed class Release08SaveProbe : SaveChangesInterceptor
{
    internal Guid? RejectAuditFor { get; set; }
    internal Guid? RejectModerationAuditFor { get; set; }
    internal bool PauseAuthenticationSave { get; set; }
    internal TaskCompletionSource Ready { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    internal TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData data,
        InterceptionResult<int> result, CancellationToken ct = default)
    {
        var tracker = data.Context!.ChangeTracker;
        if (RejectAuditFor is Guid target && tracker.Entries<AdminAuditEvent>().Any(e =>
            e.State == EntityState.Added && e.Entity.TargetId == target && e.Entity.Action == "UserSuspended"))
            throw new Release08AuditFault();
        if (RejectModerationAuditFor is Guid moderationTarget &&
            tracker.Entries<AdminAuditEvent>().Any(e =>
                e.State == EntityState.Added &&
                e.Entity.TargetId == moderationTarget))
            throw new Release08AuditFault();

        if (PauseAuthenticationSave && tracker.Entries<RefreshSession>().Any(e => e.State == EntityState.Added))
        {
            PauseAuthenticationSave = false;
            Ready.TrySetResult();
            await Release.Task.WaitAsync(TimeSpan.FromSeconds(60), ct);
        }
        return result;
    }
}
