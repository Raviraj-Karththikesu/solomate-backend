namespace Solo_Mate_backend.Interfaces.Services.Authentication;

public interface ITokenSecurityService
{
    string GenerateRefreshToken();

    string GeneratePasswordResetToken();

    byte[] HashToken(string token);

    bool VerifyToken(
        string token,
        byte[] expectedHash);
}
