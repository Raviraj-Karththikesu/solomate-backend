using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.DTOs.Authentication;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Interfaces.Services.Authentication;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Services.Authentication;

namespace SoloMate.Jwt.SqlServerTests;

/// <summary>Controllable stand-in for Google's token verification (the real one needs Google).</summary>
internal sealed class FakeGoogle : IGoogleTokenValidator
{
    internal Func<string, GoogleIdentityResult?> Handler { get; set; } = _ => null;

    public Task<GoogleIdentityResult?> ValidateAsync(string idToken, CancellationToken ct) =>
        Task.FromResult(Handler(idToken));

    internal static GoogleIdentityResult Identity(string subject, string email, bool verified = true,
        string? name = "Gina Google") =>
        new() { ProviderSubject = subject, Email = email, FullName = name, IsEmailVerified = verified };
}

internal sealed partial class IntegrationSuite
{
    private static string Unique(string label) => label + "-" + Guid.NewGuid().ToString("N")[..10];

    private async Task<AuthResponseDto> Google(GoogleIdentityResult? identity)
    {
        host.Google.Handler = _ => identity;
        using var r = host.Open();
        return await r.Auth.GoogleSignInAsync(new GoogleSignInRequestDto { IdToken = "test-token" });
    }

    private async Task GoogleRuns()
    {
        await Case("Google: a new traveler is created, linked and signed in", GoogleNewTraveler);
        await Case("Google: the same Google account signs in to the same traveler", GoogleReturning);
        await Case("Google: an existing verified traveler is linked and keeps their password", GoogleLinkVerified);
        await Case("Google: linking an unverified account invalidates its password", GoogleLinkUnverified);
        await Case("Google: provider, administrator and inactive accounts are refused", GoogleRefusedAccounts);
        await Case("Google: an unverified Google email or an invalid token creates nothing", GoogleRejected);
        await Case("Google: verification unavailable is reported as unavailable", GoogleUnavailable);
    }

    private async Task GoogleNewTraveler()
    {
        var email = Unique("g-new") + "@example.invalid";
        var response = await Google(FakeGoogle.Identity(Unique("sub"), email));

        using var r = host.Open();
        var user = await r.Db.Users.AsNoTracking().SingleAsync(u => u.Email == email);
        var links = await r.Db.ExternalIdentities.AsNoTracking().Where(x => x.UserId == user.UserId).ToArrayAsync();
        var sessions = await r.Db.RefreshSessions.AsNoTracking().Where(s => s.UserId == user.UserId).CountAsync();
        var events = await r.Db.AuthAuditEvents.Where(e => e.UserId == user.UserId).Select(e => e.EventType).ToArrayAsync();

        Require(user.Role == UserRole.Traveler && user.IsEmailVerified && user.IsActive && user.FullName == "Gina Google",
            "New account is a verified active traveler named from Google");
        Require(links.Length == 1 && links[0].Provider == "GOOGLE", "Google identity linked once");
        Require(sessions == 1 && events.SequenceEqual([AuthConstants.AuditEvents.Login]), "One session and a login audit");
        Require(response.UserId == user.UserId && response.Role == AuthConstants.Roles.Traveler &&
            await host.Bearer(response.AccessToken), "Response is a working traveler session");
    }

    private async Task GoogleReturning()
    {
        var email = Unique("g-return") + "@example.invalid";
        var subject = Unique("sub");
        var first = await Google(FakeGoogle.Identity(subject, email));
        var second = await Google(FakeGoogle.Identity(subject, email));

        using var r = host.Open();
        var users = await r.Db.Users.AsNoTracking().CountAsync(u => u.Email == email);
        var links = await r.Db.ExternalIdentities.AsNoTracking().CountAsync(x => x.ProviderSubject == subject);
        var sessions = await r.Db.RefreshSessions.AsNoTracking().CountAsync(s => s.UserId == first.UserId);

        Require(second.UserId == first.UserId && users == 1 && links == 1 && sessions == 2, "Same account, independent sessions");
    }

    private async Task GoogleLinkVerified()
    {
        var existing = await host.Seed(Unique("g-link"));
        var response = await Google(FakeGoogle.Identity(Unique("sub"), existing.Email));

        Require(response.UserId == existing.UserId, "Signed in to the existing account");
        using var r = host.Open();
        Require(await r.Db.ExternalIdentities.AsNoTracking().CountAsync(x => x.UserId == existing.UserId) == 1, "Linked");
        // The password still works: only the email-verified account keeps it.
        var login = await host.Login(existing);
        Require(login.UserId == existing.UserId, "Password sign-in still works");
    }

    private async Task GoogleLinkUnverified()
    {
        var existing = await host.Seed(Unique("g-unverified"), verified: false);
        var response = await Google(FakeGoogle.Identity(Unique("sub"), existing.Email));

        Require(response.UserId == existing.UserId, "Signed in to the existing account");
        using var r = host.Open();
        var user = await r.Db.Users.AsNoTracking().SingleAsync(u => u.UserId == existing.UserId);
        Require(user.IsEmailVerified, "Email now verified");
        await Reject(() => host.Login(existing), AuthErrorCode.InvalidCredentials);
    }

    private async Task GoogleRefusedAccounts()
    {
        var provider = await host.Seed(Unique("g-provider"));
        var admin = await host.Seed(Unique("g-admin"));
        var inactive = await host.Seed(Unique("g-inactive"), active: false);
        using (var r = host.Open())
        {
            await r.Db.Users.Where(u => u.UserId == provider.UserId)
                .ExecuteUpdateAsync(s => s.SetProperty(u => u.Role, UserRole.ServiceProvider));
            await r.Db.Users.Where(u => u.UserId == admin.UserId)
                .ExecuteUpdateAsync(s => s.SetProperty(u => u.Role, UserRole.SystemAdministrator));
        }

        foreach (var account in new[] { provider, admin, inactive })
        {
            await Reject(() => Google(FakeGoogle.Identity(Unique("sub"), account.Email)), AuthErrorCode.AccessDenied);
            using var r = host.Open();
            Require(await r.Db.ExternalIdentities.CountAsync(x => x.UserId == account.UserId) == 0 &&
                await r.Db.RefreshSessions.CountAsync(s => s.UserId == account.UserId) == 0, "Nothing linked or issued");
        }
    }

    private async Task GoogleRejected()
    {
        var email = Unique("g-bad") + "@example.invalid";

        await Reject(() => Google(FakeGoogle.Identity(Unique("sub"), email, verified: false)), AuthErrorCode.InvalidCredentials);
        await Reject(() => Google(null), AuthErrorCode.InvalidCredentials);
        await Reject(() => Google(FakeGoogle.Identity("", email)), AuthErrorCode.InvalidCredentials);

        using var r = host.Open();
        Require(!await r.Db.Users.AnyAsync(u => u.Email == email), "No account created");
    }

    private async Task GoogleUnavailable()
    {
        host.Google.Handler = _ => throw AuthServiceException.OperationUnavailable();
        using var r = host.Open();
        await Reject(() => r.Auth.GoogleSignInAsync(new GoogleSignInRequestDto { IdToken = "test-token" }),
            AuthErrorCode.OperationUnavailable);
    }
}
