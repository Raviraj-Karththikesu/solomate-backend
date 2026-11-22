using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Solo_Mate_backend.Interfaces.Services.Authentication;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Services.Authentication;

internal sealed class JwtTokenService(JwtSettings settings, TimeProvider clock) : IJwtTokenService
{
    public (string AccessToken, DateTime ExpiresAt) GenerateAccessToken(User user, Guid tokenFamilyId)
    {
        ArgumentNullException.ThrowIfNull(user);
        if (user.UserId == Guid.Empty || tokenFamilyId == Guid.Empty || !user.IsActive || !user.IsEmailVerified)
        {
            throw AuthServiceException.AccessDenied();
        }

        // Match the whole-second precision of NumericDate in the response.
        var issuedAt = DateTimeOffset.FromUnixTimeSeconds(clock.GetUtcNow().ToUnixTimeSeconds()).UtcDateTime;
        var expiresAt = issuedAt + AuthSecurityPolicy.AccessTokenLifetime;
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = settings.Issuer,
            Audience = settings.Audience,
            IssuedAt = issuedAt,
            NotBefore = issuedAt,
            Expires = expiresAt,
            SigningCredentials = new SigningCredentials(settings.SigningKey, SecurityAlgorithms.HmacSha256),
            Claims = new Dictionary<string, object>
            {
                [AuthConstants.JwtClaims.Subject] = user.UserId.ToString("D"),
                [AuthConstants.JwtClaims.Role] = AuthConstants.Roles.GetCanonicalRole(user.Role),
                [AuthConstants.JwtClaims.TokenId] = Guid.NewGuid().ToString("D"),
                [AuthConstants.JwtClaims.SessionFamilyId] = tokenFamilyId.ToString("D")
            }
        };

        return (new JsonWebTokenHandler().CreateToken(descriptor), expiresAt);
    }
}
