using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Interfaces.Services.Authentication;

public interface IJwtTokenService
{
    (string AccessToken, DateTime ExpiresAt)
        GenerateAccessToken(User user, Guid tokenFamilyId);
}
