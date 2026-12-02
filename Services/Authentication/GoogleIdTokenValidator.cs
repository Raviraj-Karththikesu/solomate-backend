using System.Security.Claims;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using Solo_Mate_backend.Interfaces.Services.Authentication;

namespace Solo_Mate_backend.Services.Authentication;

/// <summary>
/// Verifies a Google ID token: signature against Google's published keys, issuer, audience (one of the
/// configured OAuth client IDs) and expiry. Only registered when
/// <c>Authentication:Google:ClientIds</c> is configured; otherwise sign-in stays fail-closed (503).
/// </summary>
public sealed class GoogleIdTokenValidator : IGoogleTokenValidator
{
    public const string DiscoveryAddress = "https://accounts.google.com/.well-known/openid-configuration";

    private static readonly string[] Issuers = ["https://accounts.google.com", "accounts.google.com"];

    private readonly string[] _clientIds;
    private readonly IConfigurationManager<OpenIdConnectConfiguration> _configuration;
    private readonly TimeProvider _time;

    public GoogleIdTokenValidator(
        IEnumerable<string> clientIds,
        IConfigurationManager<OpenIdConnectConfiguration>? configuration = null,
        TimeProvider? time = null)
    {
        _clientIds = clientIds
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Select(id => id.Trim())
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        if (_clientIds.Length == 0)
        {
            throw new InvalidOperationException("At least one Google client ID is required.");
        }

        _configuration = configuration ?? new ConfigurationManager<OpenIdConnectConfiguration>(
            DiscoveryAddress, new OpenIdConnectConfigurationRetriever());
        _time = time ?? TimeProvider.System;
    }

    public async Task<GoogleIdentityResult?> ValidateAsync(
        string idToken, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(idToken) || idToken.Length > 8192)
        {
            return null;
        }

        OpenIdConnectConfiguration discovery;
        try
        {
            discovery = await _configuration.GetConfigurationAsync(cancellationToken);
        }
        catch (Exception)
        {
            // Google's keys cannot be fetched: nothing can be verified, so sign-in is unavailable.
            throw AuthServiceException.OperationUnavailable();
        }

        var parameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuers = Issuers,
            ValidateAudience = true,
            ValidAudiences = _clientIds,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(2),
            RequireExpirationTime = true,
            RequireSignedTokens = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKeys = discovery.SigningKeys,
            ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
            LifetimeValidator = (notBefore, expires, _, p) =>
                expires is not null &&
                expires.Value.ToUniversalTime() > _time.GetUtcNow().UtcDateTime - p.ClockSkew &&
                (notBefore is null || notBefore.Value.ToUniversalTime() <= _time.GetUtcNow().UtcDateTime + p.ClockSkew)
        };

        ClaimsPrincipal principal;
        try
        {
            principal = new JwtSecurityTokenHandler { MapInboundClaims = false }
                .ValidateToken(idToken, parameters, out _);
        }
        catch (Exception)
        {
            return null;
        }

        var subject = principal.FindFirstValue("sub");
        var email = principal.FindFirstValue("email");
        if (string.IsNullOrWhiteSpace(subject) || string.IsNullOrWhiteSpace(email))
        {
            return null;
        }

        var verified = principal.FindFirstValue("email_verified");

        return new GoogleIdentityResult
        {
            ProviderSubject = subject,
            Email = email,
            FullName = principal.FindFirstValue("name"),
            IsEmailVerified = string.Equals(verified, "true", StringComparison.OrdinalIgnoreCase)
        };
    }
}
