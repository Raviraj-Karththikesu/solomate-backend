using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using Solo_Mate_backend.Services.Authentication;

namespace SoloMate.Jwt.SqlServerTests;

/// <summary>
/// The real Google ID-token validator against tokens signed with a locally generated key that stands in
/// for Google's published keys. No network and no Google account are involved.
/// </summary>
internal static class GoogleValidatorTests
{
    private const string ClientId = "test-client.apps.googleusercontent.com";

    private sealed class FixedKeys(SecurityKey key) : IConfigurationManager<OpenIdConnectConfiguration>
    {
        public Task<OpenIdConnectConfiguration> GetConfigurationAsync(CancellationToken cancel)
        {
            var configuration = new OpenIdConnectConfiguration();
            configuration.SigningKeys.Add(key);
            return Task.FromResult(configuration);
        }

        public void RequestRefresh() { }
    }

    private sealed class UnreachableKeys : IConfigurationManager<OpenIdConnectConfiguration>
    {
        public Task<OpenIdConnectConfiguration> GetConfigurationAsync(CancellationToken cancel) =>
            throw new HttpRequestException("offline");

        public void RequestRefresh() { }
    }

    private static string Token(RsaSecurityKey signingKey, string issuer = "https://accounts.google.com",
        string audience = ClientId, DateTime? expires = null, bool verified = true, string subject = "1234567890",
        string email = "gina@example.com", string? name = "Gina Google", string algorithm = SecurityAlgorithms.RsaSha256)
    {
        var claims = new List<Claim>
        {
            new("sub", subject), new("email", email),
            new("email_verified", verified ? "true" : "false")
        };
        if (name is not null) claims.Add(new Claim("name", name));

        var token = new JwtSecurityToken(
            issuer, audience, claims,
            notBefore: (expires ?? DateTime.UtcNow.AddMinutes(30)).AddHours(-1),
            expires: expires ?? DateTime.UtcNow.AddMinutes(30),
            signingCredentials: new SigningCredentials(signingKey, algorithm));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    internal static async Task<int> Run()
    {
        var failed = 0;
        void Check(string name, bool ok)
        {
            Console.WriteLine((ok ? "PASS " : "FAIL ") + "Google validator: " + name);
            if (!ok) failed++;
        }

        using var rsa = RSA.Create(2048);
        var key = new RsaSecurityKey(rsa) { KeyId = "k1" };
        using var other = RSA.Create(2048);
        var otherKey = new RsaSecurityKey(other) { KeyId = "k1" };

        var validator = new GoogleIdTokenValidator([ClientId], new FixedKeys(new RsaSecurityKey(rsa.ExportParameters(false)) { KeyId = "k1" }));

        var good = await validator.ValidateAsync(Token(key));
        Check("a valid token is accepted with subject, email and name",
            good is { ProviderSubject: "1234567890", Email: "gina@example.com", FullName: "Gina Google", IsEmailVerified: true });

        Check("the legacy issuer form is accepted",
            await validator.ValidateAsync(Token(key, issuer: "accounts.google.com")) is not null);
        Check("an unverified email is reported as unverified",
            (await validator.ValidateAsync(Token(key, verified: false)))?.IsEmailVerified == false);
        Check("a token for another client ID is rejected",
            await validator.ValidateAsync(Token(key, audience: "someone-else")) is null);
        Check("a token from another issuer is rejected",
            await validator.ValidateAsync(Token(key, issuer: "https://evil.example")) is null);
        Check("an expired token is rejected",
            await validator.ValidateAsync(Token(key, expires: DateTime.UtcNow.AddMinutes(-10))) is null);
        Check("a token signed with a different key is rejected",
            await validator.ValidateAsync(Token(otherKey)) is null);
        Check("a token without a subject is rejected",
            await validator.ValidateAsync(Token(key, subject: "")) is null);
        Check("garbage is rejected", await validator.ValidateAsync("not-a-jwt") is null);
        Check("an empty token is rejected", await validator.ValidateAsync("") is null);

        var noneToken = new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
            "https://accounts.google.com", ClientId, [new Claim("sub", "1"), new Claim("email", "a@b.c"),
                new Claim("email_verified", "true")], DateTime.UtcNow.AddMinutes(-1), DateTime.UtcNow.AddMinutes(10)));
        Check("an unsigned token is rejected", await validator.ValidateAsync(noneToken) is null);

        var two = new GoogleIdTokenValidator(["first", ClientId], new FixedKeys(new RsaSecurityKey(rsa.ExportParameters(false)) { KeyId = "k1" }));
        Check("any configured client ID is accepted", await two.ValidateAsync(Token(key)) is not null);

        var offline = new GoogleIdTokenValidator([ClientId], new UnreachableKeys());
        var unavailable = false;
        try { await offline.ValidateAsync(Token(key)); }
        catch (AuthServiceException e) { unavailable = e.ErrorCode == AuthErrorCode.OperationUnavailable; }
        Check("unreachable Google keys mean unavailable, not accepted", unavailable);

        var noIds = false;
        try { _ = new GoogleIdTokenValidator([" ", ""]); }
        catch (InvalidOperationException) { noIds = true; }
        Check("no client IDs cannot build a validator", noIds);

        return failed;
    }
}
