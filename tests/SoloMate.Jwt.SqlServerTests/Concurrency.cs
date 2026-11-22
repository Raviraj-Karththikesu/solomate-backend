using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.DTOs.Authentication;
using Solo_Mate_backend.Services.Authentication;

namespace SoloMate.Jwt.SqlServerTests;

internal sealed partial class IntegrationSuite
{
    private enum Race { RefreshThenRefresh, LogoutThenRefresh, RefreshThenLogout, ResetThenRefresh, RefreshThenReset, DisableThenRefresh }

    private async Task Concurrent(Race race)
    {
        var user = await host.Seed("race-" + race);
        var login = await host.Login(user);
        var reset = race is Race.ResetThenRefresh or Race.RefreshThenReset ? await host.ResetGrant(user) : null;
        var before = await host.Snapshot(user);
        using var paused = host.Open();
        using var winner = host.Open();
        Require(paused.Spid != winner.Spid && paused.Db.ContextId != winner.Db.ContextId, "Expected distinct SQL sessions and EF contexts");

        if (race == Race.RefreshThenLogout) Require(await paused.Authenticate(login.AccessToken), "Paused logout authentication");
        if (race == Race.LogoutThenRefresh) Require(await winner.Authenticate(login.AccessToken), "Winning logout authentication");
        // Pause the first request AFTER its transactional reads and BEFORE its first save.
        // Let the other connection commit, then release the stale writer. No sleeps establish ordering.
        paused.Save.PauseOnce = true;
        Task stale = race switch
        {
            Race.RefreshThenLogout => paused.Logout(user.UserId, login.RefreshToken),
            Race.RefreshThenReset => Request.ResetTransaction(paused.Auth, reset!, default),
            _ => paused.Refresh(login)
        };
        AuthResponseDto? successor = null;
        try
        {
            await Task.WhenAny(paused.Save.Ready.Task, stale).WaitAsync(TimeSpan.FromSeconds(30));
            Require(paused.Save.Ready.Task.IsCompletedSuccessfully, "Stale writer failed to reach save barrier");
            switch (race)
            {
                case Race.LogoutThenRefresh:
                    await winner.Logout(user.UserId, login.RefreshToken);
                    break;
                case Race.ResetThenRefresh:
                    await Request.ResetTransaction(winner.Auth, reset!, default);
                    break;
                case Race.DisableThenRefresh:
                    await winner.Db.Users.Where(u => u.UserId == user.UserId)
                        .ExecuteUpdateAsync(b => b.SetProperty(u => u.IsActive, false));
                    break;
                default:
                    successor = await winner.Refresh(login);
                    break;
            }
        }
        finally
        {
            paused.Save.Release.TrySetResult();
            // Keep the scope alive even if the winning operation fails.
            await Task.WhenAny(stale).WaitAsync(TimeSpan.FromSeconds(45));
        }
        if (race is Race.RefreshThenLogout or Race.RefreshThenReset) await stale;
        else await Reject(() => stale, AuthErrorCode.InvalidToken);

        var state = await host.Snapshot(user);
        var live = state.Rows.Count(Live);
        Console.WriteLine($"  SPIDs={paused.Spid}/{winner.Spid}; stale writer transactions={paused.Tx.Attempts}, " +
            $"rollbacks={paused.Tx.Rollbacks}, rowversion conflicts={paused.Save.Conflicts}; persisted rows={state.Rows.Length}, live={live}.");
        Require(paused.Save.Conflicts == 1 && paused.Tx.Attempts == 2 && paused.Tx.Rollbacks >= 1 &&
            !before.User.RowVersion.SequenceEqual(state.User.RowVersion), "Real rowversion conflict, rollback and retry required");
        Require(!await host.Bearer(login.AccessToken) && (successor == null || !await host.Bearer(successor.AccessToken)),
            "A bearer from this race remained eligible");
        Require(state.Rows.Length == (successor == null ? 1 : 2) &&
            state.Events.Count(e => e == AuthConstants.AuditEvents.TokenRefresh) == (successor == null ? 0 : 1),
            "Unexpected successor or refresh audit after retry");
        if (race == Race.DisableThenRefresh)
        {
            Require(!state.User.IsActive && live == 1, "Account change must deny access without rotating the family");
            return;
        }
        var expectedAudit = race switch
        {
            Race.RefreshThenRefresh => AuthConstants.AuditEvents.TokenReuse,
            Race.RefreshThenLogout or Race.LogoutThenRefresh => AuthConstants.AuditEvents.Logout,
            _ => AuthConstants.AuditEvents.PasswordReset
        };
        Require(live == 0 && state.Rows.All(s => s.RevokedAt.HasValue) &&
            state.Events.Count(e => e == expectedAudit) == 1, "Revoked family regained an active successor or lost its audit");
        if (successor != null)
            Require(state.Rows.Single(s => s.SessionId == before.Rows.Single().SessionId).ReplacedBySessionId ==
                state.Rows.Single(s => s.ReplacedBySessionId == null).SessionId, "Invalid committed replacement chain");
    }
}
