using System.Security.Cryptography;
using System.Text;
using Solo_Mate_backend.Interfaces.Services.Authentication;

namespace Solo_Mate_backend.Services.Authentication;

public sealed class TokenSecurityService
    : ITokenSecurityService
{
    private const int TokenSizeInBytes = 32;

    public string GenerateRefreshToken()
    {
        return GenerateSecureToken();
    }

    public string GeneratePasswordResetToken()
    {
        return GenerateSecureToken();
    }

    public byte[] HashToken(string token)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(token);

        return SHA256.HashData(
            Encoding.UTF8.GetBytes(token));
    }

    public bool VerifyToken(
        string token,
        byte[] expectedHash)
    {
        if (string.IsNullOrWhiteSpace(token) ||
            expectedHash is not { Length: 32 })
        {
            return false;
        }

        var actualHash = HashToken(token);

        return CryptographicOperations.FixedTimeEquals(
            actualHash,
            expectedHash);
    }

    private static string GenerateSecureToken()
    {
        var randomBytes =
            RandomNumberGenerator.GetBytes(TokenSizeInBytes);

        return Convert.ToBase64String(randomBytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }
}
