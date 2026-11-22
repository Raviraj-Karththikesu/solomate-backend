using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.JsonWebTokens;
using Solo_Mate_backend.Interfaces.Services.Authentication;
using Solo_Mate_backend.Services.Authentication;
using static SoloMate.Jwt.ComponentTests.SessionWorkflowFixture;

namespace SoloMate.Jwt.ComponentTests;

internal static class SessionWorkflowTests
{
    private static int passed;

    internal static async Task RunAsync(IConfiguration configuration)
    {
        await LoginAndRotation(configuration);
        await CredentialRejections(configuration);
        await ExpiryAndEligibility(configuration);
        await LogoutOwnership(configuration);
        await RateLimitsAndReuse(configuration);
        await TransactionFailures(configuration);
        await Retry(configuration);
        Console.WriteLine($"{passed} service-orchestration component checks passed.");
    }

    private static void Check(bool condition, string name)
    {
        if (!condition) throw new InvalidOperationException("FAILED: " + name);
        passed++;
        Console.WriteLine("PASS " + name);
    }

    private static async Task<AuthServiceException> Reject(Func<Task> action, AuthErrorCode expected, string name)
    {
        try { await action(); }
        catch (AuthServiceException ex)
        {
            Check(ex.ErrorCode == expected && ex.InnerException == null, name);
            return ex;
        }
        throw new InvalidOperationException("Expected rejection: " + name);
    }

    private static async Task LoginAndRotation(IConfiguration config)
    {
        using var f = new SessionWorkflowFixture(config);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        f.BeforeCommit = () => { entered.SetResult(); return release.Task; };
        var login = f.Login(email: f.Account.Email.ToUpperInvariant());
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Check(!login.IsCompleted && f.SignedIds.Count == 1 && f.Sessions.Count == 0 && f.Audit.Count == 0,
            "login credentials and staged writes wait for commit");
        release.SetResult();
        var response = await login;
        var first = f.Sessions.Single();
        var jwt = new JsonWebToken(response.AccessToken);
        Check(response.UserId == f.Account.UserId && response.Role == "TRAVELER" && response.IsEmailVerified &&
            response.Email == f.Account.Email && response.FullName == f.Account.FullName && response.TokenType == "Bearer",
            "login maps the verified user to AuthResponseDto");
        Check(first.SessionId != Guid.Empty && first.TokenFamilyId != Guid.Empty && first.UserId == response.UserId &&
            first.TokenHash.SequenceEqual(SHA256.HashData(Encoding.UTF8.GetBytes(response.RefreshToken))),
            "login stages a session with the SHA-256 refresh verifier");
        Check(jwt.Subject == first.UserId.ToString() && jwt.GetPayloadValue<string>("sid") == first.TokenFamilyId.ToString() &&
            response.AccessTokenExpiresAt == jwt.ValidTo && jwt.ValidTo - jwt.IssuedAt == TimeSpan.FromMinutes(15),
            "login JWT matches subject, family and access expiry");
        Check(response.RefreshTokenExpiresAt == first.ExpiresAt && first.ExpiresAt == first.CreatedAt.AddDays(7) &&
            f.Audit.Single().EventType == AuthConstants.AuditEvents.Login, "login commits an absolute seven-day family and audit");

        f.Clock.Now = f.Clock.Now.AddSeconds(2);
        var rotateRelease = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var rotateEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        f.BeforeCommit = () => { rotateEntered.SetResult(); return rotateRelease.Task; };
        var rotation = f.Refresh(response.RefreshToken);
        await rotateEntered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Check(!rotation.IsCompleted && f.SignedIds.Count == 2 && f.Sessions.Single().RevokedAt == null,
            "replacement credentials wait for commit");
        rotateRelease.SetResult();
        var rotated = await rotation;
        var successor = f.Sessions.Single(s => s.RevokedAt == null);
        var previous = f.Sessions.Single(s => s.SessionId == first.SessionId);
        var next = new JsonWebToken(rotated.AccessToken);
        Check(successor.SessionId != first.SessionId && previous.ReplacedBySessionId == successor.SessionId &&
            previous.RevokedAt.HasValue && successor.ReplacedBySessionId == null, "rotation replaces and revokes the predecessor");
        Check(successor.TokenFamilyId == first.TokenFamilyId && successor.ExpiresAt == first.ExpiresAt &&
            rotated.RefreshTokenExpiresAt == response.RefreshTokenExpiresAt &&
            rotated.RefreshTokenExpiresAt.Kind == DateTimeKind.Utc, "rotation preserves absolute family expiry and identity");
        Check(rotated.RefreshToken != response.RefreshToken &&
            successor.TokenHash.SequenceEqual(SHA256.HashData(Encoding.UTF8.GetBytes(rotated.RefreshToken))) &&
            next.Id != jwt.Id && next.GetPayloadValue<string>("sid") == first.TokenFamilyId.ToString() &&
            next.ValidTo == rotated.AccessTokenExpiresAt, "rotation issues fresh refresh token and jti in the same family");
        Check(f.Audit.Count == 2 && f.Audit.Last().EventType == AuthConstants.AuditEvents.TokenRefresh &&
            await f.Authenticate(response.AccessToken) && await f.Authenticate(rotated.AccessToken),
            "committed rotation audits once and keeps both family bearers eligible");
    }

    private static async Task CredentialRejections(IConfiguration config)
    {
        using var f = new SessionWorkflowFixture(config);
        var wrong = await Reject(() => f.Login(password: Guid.NewGuid().ToString()), AuthErrorCode.InvalidCredentials, "wrong password");
        Check(!f.Hasher.LastUsedDummy, "known account verifies its stored hash");
        var unknown = await Reject(() => f.Login(email: "unknown@example.invalid"), AuthErrorCode.InvalidCredentials, "unknown account");
        Check(f.Hasher.LastUsedDummy && f.Hasher.Verifications == 2 && wrong.Message == unknown.Message,
            "unknown account performs real dummy verification and returns the same credential error");
        f.Account.IsActive = false;
        await Reject(() => f.Login(), AuthErrorCode.InvalidCredentials, "inactive account");
        f.Account.IsActive = true;
        f.Account.IsEmailVerified = false;
        await Reject(() => f.Login(password: Guid.NewGuid().ToString()), AuthErrorCode.InvalidCredentials,
            "invalid password hides verification status");
        await Reject(() => f.Login(), AuthErrorCode.VerificationRequired, "unverified account with valid password");
        f.Account.PasswordHash = null;
        await Reject(() => f.Login(), AuthErrorCode.InvalidCredentials, "account without local credentials");
        Check(f.Hasher.LastUsedDummy && f.Transactions == 0 && f.SignedIds.Count == 0 && f.Sessions.Count == 0,
            "rejected logins cannot stage or issue credentials");
    }

    private static async Task ExpiryAndEligibility(IConfiguration config)
    {
        using var f = new SessionWorkflowFixture(config);
        var login = await f.Login();
        f.Account.IsActive = false;
        await Reject(() => f.Refresh(login.RefreshToken), AuthErrorCode.InvalidToken, "refresh rejects inactive user");
        f.Account.IsActive = true;
        f.Account.IsEmailVerified = false;
        await Reject(() => f.Refresh(login.RefreshToken), AuthErrorCode.InvalidToken, "refresh rejects unverified user");
        f.Account.IsEmailVerified = true;
        f.Clock.Now = new DateTimeOffset(login.RefreshTokenExpiresAt);
        await Reject(() => f.Refresh(login.RefreshToken), AuthErrorCode.InvalidToken, "refresh rejects at the absolute expiry");
        Check(f.Sessions.Count == 1 && f.Commits == 1 && f.SignedIds.Count == 1, "ineligible refresh never rotates or signs");
    }

    private static async Task LogoutOwnership(IConfiguration config)
    {
        using var f = new SessionWorkflowFixture(config);
        var a = await f.Login();
        var parallel = await f.Login();
        var other = await f.Login(f.AddAccount("other@example.invalid").Email);
        await Reject(() => f.Logout(a.UserId, a.RefreshToken), AuthErrorCode.AccessDenied, "logout requires trusted identity");
        Check(await f.Authenticate(a.AccessToken), "logout actor is authenticated by the bearer handler");
        await Reject(() => f.Logout(other.UserId, a.RefreshToken), AuthErrorCode.AccessDenied, "logout rejects inconsistent actor argument");
        await Reject(() => f.Logout(a.UserId, other.RefreshToken), AuthErrorCode.InvalidToken, "logout rejects another user's refresh token");
        await Reject(() => f.Logout(a.UserId, parallel.RefreshToken), AuthErrorCode.InvalidToken, "logout rejects another family of same user");
        Check(f.Sessions.All(s => s.RevokedAt == null), "rejected logout leaves all families live");
        f.NextFault = Fault.Commit;
        await Reject(() => f.Logout(a.UserId, a.RefreshToken), AuthErrorCode.OperationUnavailable, "logout commit failure");
        Check(await f.Authenticate(a.AccessToken) && f.Audit.Count == 3, "failed logout has no durable revocation or audit in double");
        await f.Logout(a.UserId, a.RefreshToken);
        Check(f.Sessions.Count(s => s.RevokedAt.HasValue) == 1 && f.Audit.Last().EventType == AuthConstants.AuditEvents.Logout,
            "logout commits family revocation and audit");
        Check(!await f.Authenticate(a.AccessToken) && await f.Authenticate(parallel.AccessToken) &&
            await f.Authenticate(other.AccessToken), "subsequent bearer validation denies only the logged-out family");
        await Reject(() => f.Refresh(a.RefreshToken), AuthErrorCode.InvalidToken, "logged-out refresh token is unusable");
    }

    private static async Task RateLimitsAndReuse(IConfiguration config)
    {
        using (var loginLimited = new SessionWorkflowFixture(config, AuthRateLimitOperation.Login))
        {
            await loginLimited.Login();
            var error = await Reject(() => loginLimited.Login(), AuthErrorCode.RateLimitExceeded, "login throttling");
            Check(error.RetryAfter > TimeSpan.Zero && loginLimited.Hasher.Verifications == 1 &&
                loginLimited.Commits == 1, "throttled login preserves retry-after and skips password verification");
        }
        using (var logoutLimited = new SessionWorkflowFixture(config, AuthRateLimitOperation.Logout))
        {
            var login = await logoutLimited.Login();
            var another = await logoutLimited.Login();
            await logoutLimited.Authenticate(login.AccessToken);
            await Reject(() => logoutLimited.Logout(login.UserId, another.RefreshToken), AuthErrorCode.InvalidToken,
                "invalid logout consumes the normal rate-limit budget");
            await Reject(() => logoutLimited.Logout(login.UserId, login.RefreshToken), AuthErrorCode.RateLimitExceeded, "logout throttling");
            Check(await logoutLimited.Authenticate(login.AccessToken), "throttled logout cannot revoke the family");
        }
        using var f = new SessionWorkflowFixture(config, AuthRateLimitOperation.RefreshToken);
        var original = await f.Login();
        var other = await f.Login();
        var rotated = await f.Refresh(original.RefreshToken);
        await Reject(() => f.Refresh(rotated.RefreshToken), AuthErrorCode.RateLimitExceeded, "live successor respects refresh throttling");
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        f.BeforeCommit = () => { entered.SetResult(); return release.Task; };
        var replay = f.Refresh(original.RefreshToken);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Check(!replay.IsCompleted && await f.Authenticate(rotated.AccessToken),
            "reuse rejection waits for family revocation to commit");
        release.SetResult();
        await Reject(() => replay, AuthErrorCode.InvalidToken, "reuse takes priority over refresh throttling");
        Check(f.SignedIds.Count == 3 && f.Sessions.Count == 3 && f.Audit.Count == 4 &&
            f.Audit.Last().EventType == AuthConstants.AuditEvents.TokenReuse, "reuse commits audit without issuing any tokens");
        Check(!await f.Authenticate(original.AccessToken) && !await f.Authenticate(rotated.AccessToken) &&
            await f.Authenticate(other.AccessToken), "reuse invalidates the complete affected family");
    }

    private static async Task TransactionFailures(IConfiguration config)
    {
        foreach (var fault in new[] { Fault.Sign, Fault.Save, Fault.Commit })
        {
            using var f = new SessionWorkflowFixture(config);
            f.NextFault = fault;
            var error = await Reject(() => f.Login(), AuthErrorCode.OperationUnavailable, $"login {fault} failure");
            Check(!error.ToString().Contains("Private test fault details.") && f.Sessions.Count == 0 &&
                f.Audit.Count == 0 && !f.Account.UpdatedAt.HasValue && f.Commits == 0,
                $"login {fault} failure returns a safe error and discards writes in double");
            var login = await f.Login();
            f.NextFault = fault;
            await Reject(() => f.Refresh(login.RefreshToken), AuthErrorCode.OperationUnavailable, $"refresh {fault} failure");
            Check(f.Sessions.Single().RevokedAt == null && f.Sessions.Single().ReplacedBySessionId == null &&
                f.Audit.Count == 1 && f.Commits == 1 && await f.Authenticate(login.AccessToken),
                $"refresh {fault} failure preserves the original committed session in double");
            var retry = await f.Refresh(login.RefreshToken);
            Check(await f.Authenticate(retry.AccessToken), $"client can rotate after simulated {fault} rollback");
        }
    }

    private static async Task Retry(IConfiguration config)
    {
        using var f = new SessionWorkflowFixture(config);
        var login = await f.Login();
        f.NextFault = Fault.Concurrency;
        var rotated = await f.Refresh(login.RefreshToken);
        var returnedId = new JsonWebToken(rotated.AccessToken).Id;
        Check(f.SignedIds.Count == 3 && f.SignedIds[1] != returnedId && f.SignedIds[2] == returnedId,
            "only the successful retry's signed token reaches the caller");
        Check(f.Transactions == 3 && f.Saves == 3 && f.Commits == 2 && f.Sessions.Count == 2 &&
            f.Audit.Count == 2 && f.Sessions.Count(s => s.RevokedAt == null) == 1, "retried refresh publishes one successor and one refresh audit");
    }
}
