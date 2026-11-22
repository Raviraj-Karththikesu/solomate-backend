using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Solo_Mate_backend.Interfaces.Services.Authentication;

namespace Solo_Mate_backend.Services.Authentication;

public sealed class AuthRequestContext : IAuthRequestContext
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public AuthRequestContext(
        IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor
            ?? throw new ArgumentNullException(
                nameof(httpContextAccessor));
    }

    public string GetRequiredIpAddressKey()
    {
        var context = _httpContextAccessor.HttpContext;

        if (context is null)
        {
            throw AuthServiceException.OperationUnavailable();
        }

        var ipAddress =
            context.Connection.RemoteIpAddress;

        if (ipAddress is null)
        {
            throw AuthServiceException.OperationUnavailable();
        }

        return AuthRateLimitKeyFactory
            .CreateIpAddressKey(ipAddress);
    }

    public Guid? GetAuthenticatedUserId()
    {
        return GetAuthenticatedGuidClaim(
            AuthConstants.JwtClaims.Subject);
    }

    public Guid? GetAuthenticatedSessionFamilyId()
    {
        return GetAuthenticatedGuidClaim(
            AuthConstants.JwtClaims.SessionFamilyId);
    }

    private Guid? GetAuthenticatedGuidClaim(
        string claimType)
    {
        var principal =
            _httpContextAccessor.HttpContext?.User;

        if (principal is null)
        {
            return null;
        }

        var authenticatedIdentities = principal.Identities
            .Where(identity => identity.IsAuthenticated)
            .ToArray();

        if (authenticatedIdentities.Length != 1)
        {
            return null;
        }

        var identity = authenticatedIdentities[0];

        var claims = identity.FindAll(claimType).ToArray();

        if (claims.Length != 1)
        {
            return null;
        }

        if (!Guid.TryParse(
                claims[0].Value,
                out var identifier) ||
            identifier == Guid.Empty)
        {
            return null;
        }

        return identifier;
    }
}
