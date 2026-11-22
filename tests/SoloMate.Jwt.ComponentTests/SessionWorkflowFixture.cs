using System.Net;
using System.Reflection;
using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Solo_Mate_backend.DTOs.Authentication;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Interfaces.Repositories.Authentication;
using Solo_Mate_backend.Interfaces.Services.Authentication;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Repositories.Authentication;
using Solo_Mate_backend.Services.Authentication;

namespace SoloMate.Jwt.ComponentTests;

// Each transaction gets private copies. Publishing those copies models a known
// successful commit; this double does not model EF tracking, SQL locks or transport failures.
internal sealed class SessionWorkflowFixture : IAuthUserRepository, IRefreshSessionRepository,
    IAuthAuditEventRepository, IAuthUnitOfWork, IJwtTokenService, IDisposable
{
    internal enum Fault { None, Sign, Save, Commit, Concurrency }
    private readonly ServiceProvider provider;
    private readonly IServiceScope scope;
    private readonly IJwtTokenService signer;
    private readonly TestContext requests = new();
    private static readonly PasswordHasherService RealHasher = new();
    internal static readonly string Password = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
    private static readonly string AccountHash = RealHasher.HashPassword(Password);
    internal RecordingHasher Hasher { get; } = new(RealHasher);
    internal AuthService Service { get; }
    internal TestClock Clock { get; } = new();
    internal Fault NextFault { get; set; }
    internal Func<Task>? BeforeCommit { get; set; }
    internal List<string> SignedIds { get; } = [];
    internal int Transactions { get; private set; }
    internal int Saves { get; private set; }
    internal int Commits { get; private set; }
    private State committed = new();
    private State? pending;
    private State Pending => pending ?? throw new InvalidOperationException("Expected an active test transaction.");
    internal User Account => committed.Users[0];
    internal IReadOnlyList<RefreshSession> Sessions => committed.Sessions;
    internal IReadOnlyList<AuthAuditEvent> Audit => committed.Audit;

    internal SessionWorkflowFixture(IConfiguration config, AuthRateLimitOperation? limited = null)
    {
        AddAccount("traveler@example.invalid");
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(Clock);
        services.AddSingleton<IHttpContextAccessor>(requests);
        services.AddSingleton<IRefreshSessionRepository>(this);
        services.AddJwtSecurityFoundation(config);
        provider = services.BuildServiceProvider(validateScopes: true);
        scope = provider.CreateScope();
        signer = scope.ServiceProvider.GetRequiredService<IJwtTokenService>();
        var limiter = new AuthRateLimiter(new AuthRateLimitOptions
        {
            Rules = (from operation in Enum.GetValues<AuthRateLimitOperation>()
                     from dimension in Enum.GetValues<AuthRateLimitDimension>()
                     select new AuthRateLimitRule
                     {
                         Operation = operation, Dimension = dimension,
                         PermitLimit = operation == limited ? 1 : 100, Window = TimeSpan.FromMinutes(1)
                     }).ToArray()
        }, Clock);
        Service = new AuthService(this, Unused<IVerificationChallengeRepository>(), Unused<IPasswordResetTokenRepository>(),
            this, Unused<IExternalIdentityRepository>(), this, this, Hasher, Unused<IPasswordPolicyService>(),
            Unused<IOtpSecurityService>(), new TokenSecurityService(), Unused<IAuthEmailService>(), this,
            Unused<IGoogleTokenValidator>(), limiter, Clock, new AuthRequestContext(requests));
        requests.HttpContext!.Connection.RemoteIpAddress = IPAddress.Loopback;
    }

    internal User AddAccount(string email)
    {
        var user = new User { FullName = "Test Traveler", Email = email, IsEmailVerified = true,
            Role = UserRole.Traveler, PasswordHash = AccountHash, RowVersion = [1] };
        committed.Users.Add(user);
        return user;
    }

    internal Task<AuthResponseDto> Login(string? email = null, string? password = null) =>
        Service.LoginAsync(new LoginRequestDto { Email = email ?? Account.Email, Password = password ?? Password });

    internal Task<AuthResponseDto> Refresh(string token) =>
        Service.RefreshTokenAsync(new RefreshTokenRequestDto { RefreshToken = token });

    internal Task Logout(Guid userId, string token) =>
        Service.LogoutAsync(userId, new LogoutRequestDto { RefreshToken = token });

    internal async Task<bool> Authenticate(string token)
    {
        using var request = provider.CreateScope();
        var context = new DefaultHttpContext { RequestServices = request.ServiceProvider };
        context.Request.Headers.Authorization = "Bearer " + token;
        var result = await context.AuthenticateAsync();
        requests.HttpContext!.User = result.Principal ?? new ClaimsPrincipal();
        return result.Succeeded;
    }

    public async Task<TResult> ExecuteInTransactionAsync<TResult>(Func<CancellationToken, Task<TResult>> operation,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (pending != null) throw new InvalidOperationException("Unexpected nested transaction.");
        Transactions++;
        pending = committed.Copy();
        try
        {
            var result = await operation(cancellationToken);
            Saves++;
            FailIf(Fault.Save);
            if (NextFault == Fault.Concurrency)
            {
                NextFault = Fault.None;
                throw new DbUpdateConcurrencyException();
            }
            if (BeforeCommit != null) await BeforeCommit();
            cancellationToken.ThrowIfCancellationRequested();
            FailIf(Fault.Commit);
            committed = Pending;
            Commits++;
            return result;
        }
        finally { pending = null; }
    }

    private void FailIf(Fault fault)
    {
        if (NextFault != fault) return;
        NextFault = Fault.None;
        throw new InvalidOperationException("Private test fault details.");
    }

    public (string AccessToken, DateTime ExpiresAt) GenerateAccessToken(User user, Guid tokenFamilyId)
    {
        _ = Pending;
        FailIf(Fault.Sign);
        var result = signer.GenerateAccessToken(user, tokenFamilyId);
        SignedIds.Add(new JsonWebToken(result.AccessToken).Id);
        return result;
    }

    public Task<User?> GetReadOnlyByNormalizedEmailAsync(string email, CancellationToken cancellationToken) =>
        Task.FromResult(committed.Users.SingleOrDefault(u => u.Email.ToUpperInvariant() == email));
    public Task<User?> GetFreshByIdAsync(Guid id, CancellationToken cancellationToken) =>
        Task.FromResult(Pending.Users.SingleOrDefault(u => u.UserId == id));
    public Task<RefreshSession?> GetReadOnlyByTokenHashAsync(byte[] hash, CancellationToken cancellationToken) =>
        Task.FromResult(committed.Sessions.SingleOrDefault(s => s.TokenHash.SequenceEqual(hash)));
    public Task<RefreshSession?> GetFreshByTokenHashAsync(byte[] hash, CancellationToken cancellationToken) =>
        Task.FromResult(Pending.Sessions.SingleOrDefault(s => s.TokenHash.SequenceEqual(hash)));
    public Task<IReadOnlyList<RefreshSession>> GetByTokenFamilyIdAsync(Guid id, Guid family, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<RefreshSession>>(Pending.Sessions.Where(s => s.UserId == id && s.TokenFamilyId == family).ToList());
    public Task<bool> IsBearerEligibleAsync(Guid id, Guid family, UserRole role, DateTime now, CancellationToken cancellationToken) =>
        Task.FromResult(RefreshSessionRepository.EligibleSessions(committed.Users.AsQueryable(),
            committed.Sessions.AsQueryable(), id, family, role, now).Any());
    public Task AddAsync(RefreshSession session, CancellationToken cancellationToken)
    {
        Pending.Sessions.Add(session);
        return Task.CompletedTask;
    }
    public Task AddAsync(AuthAuditEvent entry, CancellationToken cancellationToken)
    {
        Pending.Audit.Add(entry);
        return Task.CompletedTask;
    }

    Task<RefreshSession?> IRefreshSessionRepository.GetByIdAsync(Guid id, CancellationToken ct) => throw new NotSupportedException();
    public Task<RefreshSession?> GetByTokenHashAsync(byte[] hash, CancellationToken ct) => throw new NotSupportedException();
    public Task<IReadOnlyList<RefreshSession>> GetUnrevokedByUserIdAsync(Guid id, CancellationToken ct) => throw new NotSupportedException();
    public Task<User?> GetByIdAsync(Guid id, CancellationToken ct) => throw new NotSupportedException();
    public Task<User?> GetByNormalizedEmailAsync(string email, CancellationToken ct) => throw new NotSupportedException();
    public Task<User?> GetReadOnlyByIdAsync(Guid id, CancellationToken ct) => throw new NotSupportedException();
    public Task<bool> ExistsByNormalizedEmailAsync(string email, CancellationToken ct) => throw new NotSupportedException();
    public Task AddAsync(User user, CancellationToken ct) => throw new NotSupportedException();
    public Task<int> SaveChangesAsync(CancellationToken ct) => throw new NotSupportedException();

    private sealed class State
    {
        internal List<User> Users { get; init; } = [];
        internal List<RefreshSession> Sessions { get; init; } = [];
        internal List<AuthAuditEvent> Audit { get; init; } = [];
        internal State Copy() => new()
        {
            Users = Users.Select(u => new User { UserId = u.UserId, Email = u.Email, FullName = u.FullName,
                Role = u.Role, IsActive = u.IsActive, IsEmailVerified = u.IsEmailVerified, PasswordHash = u.PasswordHash,
                UpdatedAt = u.UpdatedAt, RowVersion = u.RowVersion.ToArray() }).ToList(),
            Sessions = Sessions.Select(s => new RefreshSession { SessionId = s.SessionId, TokenFamilyId = s.TokenFamilyId,
                UserId = s.UserId, TokenHash = s.TokenHash.ToArray(), ExpiresAt = s.ExpiresAt, CreatedAt = s.CreatedAt,
                RevokedAt = s.RevokedAt, ReplacedBySessionId = s.ReplacedBySessionId, DeviceMeta = s.DeviceMeta }).ToList(),
            Audit = [.. Audit]
        };
    }

    internal sealed class RecordingHasher(IPasswordHasher inner) : IPasswordHasher
    {
        internal int Verifications { get; private set; }
        internal bool LastUsedDummy { get; private set; }
        public string DummyPasswordHash => inner.DummyPasswordHash;
        public string HashPassword(string password) => inner.HashPassword(password);
        public bool NeedsRehash(string hash) => inner.NeedsRehash(hash);
        public bool VerifyPassword(string password, string hash)
        {
            Verifications++;
            LastUsedDummy = hash == DummyPasswordHash;
            return inner.VerifyPassword(password, hash);
        }
    }

    internal sealed class TestClock : TimeProvider
    {
        internal DateTimeOffset Now = DateTimeOffset.FromUnixTimeSeconds(DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        public override DateTimeOffset GetUtcNow() => Now;
    }
    private sealed class TestContext : IHttpContextAccessor
    {
        public HttpContext? HttpContext { get; set; } = new DefaultHttpContext();
    }
    private static T Unused<T>() where T : class => DispatchProxy.Create<T, UnusedDependency>();
    public class UnusedDependency : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? method, object?[]? arguments) => throw new NotSupportedException();
    }
    public void Dispose()
    {
        scope.Dispose();
        provider.Dispose();
    }
}
