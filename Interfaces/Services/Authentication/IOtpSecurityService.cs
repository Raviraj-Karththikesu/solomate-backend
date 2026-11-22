namespace Solo_Mate_backend.Interfaces.Services.Authentication;

public interface IOtpSecurityService
{
    string GenerateCode();

    byte[] GenerateCodeVerifier(
        Guid challengeId,
        Guid userId,
        string purpose,
        string code);

    bool VerifyCode(
        Guid challengeId,
        Guid userId,
        string purpose,
        string code,
        byte[] expectedVerifier);
}
