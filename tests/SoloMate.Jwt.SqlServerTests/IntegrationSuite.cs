using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using Solo_Mate_backend.DTOs.Authentication;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Services.Authentication;
using static Solo_Mate_backend.Services.Authentication.AuthConstants.AuditEvents;

namespace SoloMate.Jwt.SqlServerTests;

internal sealed partial class IntegrationSuite(TestHost host)
{
    private int passed;
    internal int Failed { get; private set; }

    internal async Task Run()
    {
        await Case("Login persistence, hash, claims, audit and independent families", LoginPersistence);
        await Case("Invalid credentials", () => LoginRejection("bad-password", true, true, AuthErrorCode.InvalidCredentials));
        await Case("Inactive login", () => LoginRejection("inactive-login", false, true, AuthErrorCode.InvalidCredentials));
        await Case("Unverified login", () => LoginRejection("unverified-login", true, false, AuthErrorCode.VerificationRequired));
        await Case("Refresh rotation, relationship and absolute expiry", Rotation);
        await Case("Refresh reuse commits revocation and audit", Replay);
        await Case("Absolute family expiry rejects refresh and bearer", Expiry);
        await Case("Logout ownership, revocation and bearer isolation", LogoutOwnership);
        await Case("Current account flags and role", AccountEligibility);
        await Case("Public reset gate and private reset transaction", PasswordReset);
        await Case("Composite replacement foreign key", ReplacementConstraint);
        foreach (var rotate in new[] { false, true })
        foreach (var fault in new[] { "sign", "save", "before-commit" })
            await Case($"{(rotate ? "Refresh" : "Login")} rollback at {fault}", () => Rollback(rotate, fault));
        foreach (var race in Enum.GetValues<Race>())
            await Case("Concurrent " + race, () => Concurrent(race));
        await GoogleRuns();
        Console.WriteLine($"SQL Server integration scenarios: {passed} passed, {Failed} failed.");
    }

    private async Task Case(string name, Func<Task> test)
    {
        try { await test(); passed++; Console.WriteLine("PASS " + name); }
        catch (Exception ex) { Failed++; Console.WriteLine($"FAIL {name}: {Program.Describe(ex)}"); }
    }

    private static void Require(bool ok, string message)
    {
        if (!ok) throw new AssertionFailure(message);
    }

    private static async Task Reject(Func<Task> operation, AuthErrorCode expected)
    {
        try { await operation(); }
        catch (AuthServiceException e)
        {
            Require(e.ErrorCode == expected, $"Expected {expected}, received {e.ErrorCode}.");
            return;
        }
        throw new AssertionFailure($"Expected {expected}, operation succeeded.");
    }

    private static Guid Family(AuthResponseDto dto) =>
        Guid.Parse(new JsonWebToken(dto.AccessToken).GetPayloadValue<string>("sid"));
    private static byte[] Hash(string raw) => SHA256.HashData(Encoding.UTF8.GetBytes(raw));
    private static bool Live(RefreshSession s) =>
        s.RevokedAt == null && s.ReplacedBySessionId == null && s.ExpiresAt > DateTime.UtcNow;

    private async Task LoginPersistence()
    {
        var user = await host.Seed("login");
        var first = await host.Login(user);
        var second = await host.Login(user);
        var state = await host.Snapshot(user);
        var row = state.Rows.Single(s => s.TokenFamilyId == Family(first));
        Require(state.Rows.Length == 2 && Family(first) != Family(second) && state.Rows.All(Live), "Independent families");
        Require(row.UserId == first.UserId && row.TokenHash.SequenceEqual(Hash(first.RefreshToken)) &&
            row.TokenHash.Length == 32 && first.RefreshToken.Length == 43, "Persisted SHA-256 verifier");
        Require(state.Events.Count(e => e == Login) == 2 && await host.Bearer(first.AccessToken), "Login audit and bearer");
    }

    private async Task LoginRejection(string label, bool active, bool verified, AuthErrorCode error)
    {
        var user = await host.Seed(label, active, verified);
        using var r = host.Open();
        await Reject(() => r.Login(user, active && verified ? "incorrect-test-input" : host.Password), error);
        var state = await host.Snapshot(user);
        Require(state.Rows.Length == 0 && state.Events.Length == 0 && r.Sign.Calls == 0, "Rejected login wrote data");
    }

    private async Task Rotation()
    {
        var user = await host.Seed("rotate");
        var original = await host.Login(user);
        var before = (await host.Snapshot(user)).Rows.Single();
        using var r = host.Open();
        var next = await r.Refresh(original);
        var state = await host.Snapshot(user);
        var old = state.Rows.Single(s => s.SessionId == before.SessionId);
        var current = state.Rows.Single(Live);
        Require(state.Rows.Length == 2 && old.RevokedAt.HasValue && old.ReplacedBySessionId == current.SessionId &&
            current.SessionId != old.SessionId && !old.RowVersion.SequenceEqual(before.RowVersion), "Replacement link or rowversion");
        Require(state.Rows.All(s => s.TokenFamilyId == Family(original) && s.ExpiresAt == before.ExpiresAt) &&
            before.ExpiresAt == before.CreatedAt.AddDays(7) && Family(next) == Family(original), "Family deadline or identity changed");
        Require(new JsonWebToken(original.AccessToken).Id != new JsonWebToken(next.AccessToken).Id &&
            current.TokenHash.SequenceEqual(Hash(next.RefreshToken)) && !old.TokenHash.SequenceEqual(current.TokenHash) &&
            state.Events.Count(e => e == TokenRefresh) == 1 && await host.Bearer(original.AccessToken) &&
            await host.Bearer(next.AccessToken), "Replacement JWT, hash, audit or bearer");
    }

    private async Task Replay()
    {
        var user = await host.Seed("replay");
        var original = await host.Login(user);
        var independent = await host.Login(user);
        using var rotation = host.Open();
        var next = await rotation.Refresh(original);
        using var replay = host.Open();
        await Reject(() => replay.Refresh(original), AuthErrorCode.InvalidToken);
        var state = await host.Snapshot(user);
        Require(replay.Sign.Calls == 0 && replay.Tx.Rollbacks == 0 && state.Rows.Length == 3 &&
            state.Rows.Where(s => s.TokenFamilyId == Family(original)).All(s => s.RevokedAt.HasValue) &&
            state.Events.Count(e => e == TokenReuse) == 1 && !await host.Bearer(original.AccessToken) &&
            !await host.Bearer(next.AccessToken) && await host.Bearer(independent.AccessToken), "Replay commit was not durable");
    }

    private async Task Expiry()
    {
        var user = await host.Seed("expiry");
        var dto = await host.Login(user);
        using var r = host.Open();
        await r.Db.RefreshSessions.Where(s => s.UserId == user.UserId)
            .ExecuteUpdateAsync(u => u.SetProperty(s => s.ExpiresAt, DateTime.UtcNow.AddSeconds(-1)));
        await Reject(() => r.Refresh(dto), AuthErrorCode.InvalidToken);
        Require(!await host.Bearer(dto.AccessToken) && (await host.Snapshot(user)).Rows.Length == 1, "Expired family eligible");
    }

    private async Task LogoutOwnership()
    {
        var user = await host.Seed("logout");
        var other = await host.Seed("other-logout");
        var dto = await host.Login(user);
        var parallel = await host.Login(user);
        var foreign = await host.Login(other);
        using var r = host.Open();
        Require(await r.Authenticate(dto.AccessToken), "Actor authentication failed");
        await Reject(() => r.Logout(other.UserId, dto.RefreshToken), AuthErrorCode.AccessDenied);
        await Reject(() => r.Logout(user.UserId, foreign.RefreshToken), AuthErrorCode.InvalidToken);
        await Reject(() => r.Logout(user.UserId, parallel.RefreshToken), AuthErrorCode.InvalidToken);
        Require((await host.Snapshot(user)).Rows.All(Live) && await host.Bearer(foreign.AccessToken), "Denied logout changed a family");
        await r.Logout(user.UserId, dto.RefreshToken);
        var state = await host.Snapshot(user);
        Require(state.Rows.Single(s => s.TokenFamilyId == Family(dto)).RevokedAt.HasValue &&
            state.Events.Count(e => e == Logout) == 1 && !await host.Bearer(dto.AccessToken) &&
            await host.Bearer(parallel.AccessToken) && await host.Bearer(foreign.AccessToken), "Logout scope or audit");
    }

    private async Task AccountEligibility()
    {
        var user = await host.Seed("eligibility");
        var dto = await host.Login(user);
        using var r = host.Open();
        var account = r.Db.Users.Where(u => u.UserId == user.UserId);
        await account.ExecuteUpdateAsync(b => b.SetProperty(u => u.IsActive, false));
        Require(!await host.Bearer(dto.AccessToken), "Inactive bearer accepted");
        await account.ExecuteUpdateAsync(b => b.SetProperty(u => u.IsActive, true).SetProperty(u => u.IsEmailVerified, false));
        Require(!await host.Bearer(dto.AccessToken), "Unverified bearer accepted");
        await account.ExecuteUpdateAsync(b => b.SetProperty(u => u.IsEmailVerified, true)
            .SetProperty(u => u.Role, UserRole.ServiceProvider));
        Require(!await host.Bearer(dto.AccessToken), "Stale role accepted");
    }

    private async Task PasswordReset()
    {
        var user = await host.Seed("reset");
        var a = await host.Login(user);
        var b = await host.Login(user);
        var grant = await host.ResetGrant(user);
        using var r = host.Open();
        await Reject(() => r.Auth.ResetPasswordAsync(grant), AuthErrorCode.OperationUnavailable);
        await Request.ResetTransaction(r.Auth, grant, default);
        var state = await host.Snapshot(user);
        Require(state.Rows.Length == 2 && state.Rows.All(s => s.RevokedAt.HasValue) &&
            state.Events.Count(e => e == AuthConstants.AuditEvents.PasswordReset) == 1 &&
            !await host.Bearer(a.AccessToken) && !await host.Bearer(b.AccessToken), "Private reset did not revoke both families");
        using var verify = host.Open();
        Require(await verify.Db.PasswordResetTokens.AnyAsync(t => t.UserId == user.UserId && t.UsedAt != null) &&
            state.User.PasswordHash != user.PasswordHash, "Reset token consumption or password change missing");
    }

    private async Task ReplacementConstraint()
    {
        var user = await host.Seed("foreign-key");
        await host.Login(user);
        await host.Login(user);
        var rows = (await host.Snapshot(user)).Rows;
        using var r = host.Open();
        try
        {
            await r.Db.RefreshSessions.Where(s => s.SessionId == rows[0].SessionId)
                .ExecuteUpdateAsync(b => b.SetProperty(s => s.ReplacedBySessionId, rows[1].SessionId));
        }
        catch (SqlException ex) when (ex.Number == 547)
        {
            Require((await host.Snapshot(user)).Rows.All(Live), "Failed FK update changed rows");
            Console.WriteLine("  SQL 547 rejected a cross-family replacement.");
            return;
        }
        throw new AssertionFailure("Expected SQL foreign-key rejection.");
    }

    private async Task Rollback(bool rotate, string fault)
    {
        var user = await host.Seed($"rollback-{rotate}-{fault}");
        var login = rotate ? await host.Login(user) : null;
        var before = await host.Snapshot(user);
        using var r = host.Open();
        r.Sign.Reject = fault == "sign";
        r.Save.RejectAudit = fault == "save";
        if (fault == "before-commit") r.Tx.RejectCommitFor = user.UserId;
        await Reject(() => login == null ? r.Login(user, host.Password) : r.Refresh(login), AuthErrorCode.OperationUnavailable);
        var after = await host.Snapshot(user);
        Require(r.Sign.Calls == 1 && r.Tx.Rollbacks == 1 && before.User.RowVersion.SequenceEqual(after.User.RowVersion) &&
            before.Events.SequenceEqual(after.Events) && before.Rows.Length == after.Rows.Length, "Rollback evidence missing");
        if (login != null)
            Require(after.Rows.Single().RowVersion.SequenceEqual(before.Rows.Single().RowVersion) &&
                after.Rows.All(Live) && await host.Bearer(login.AccessToken), "Failed rotation changed predecessor");
        if (fault == "save") Require(r.Save.SqlError == 547, "Expected actual audit foreign-key violation");
        if (fault == "before-commit") Require(r.Tx.RowsSeenBeforeRollback == before.Rows.Length + 1, "SQL changes never reached transaction");
        Console.WriteLine($"  Rollbacks={r.Tx.Rollbacks}, SQL error={r.Save.SqlError}, in-transaction rows observed before commit fault={r.Tx.RowsSeenBeforeRollback}.");
    }
}
