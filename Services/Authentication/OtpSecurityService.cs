using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Solo_Mate_backend.Interfaces.Services.Authentication;

namespace Solo_Mate_backend.Services.Authentication;

public sealed class OtpSecurityService : IOtpSecurityService
{
    private readonly byte[] _secretKey;
    private readonly int _codeLength;

    public OtpSecurityService(
        byte[] secretKey,
        int codeLength)
    {
        ArgumentNullException.ThrowIfNull(secretKey);

        if (secretKey.Length < 32)
        {
            throw new ArgumentException(
                "OTP secret key must contain at least 32 bytes.",
                nameof(secretKey));
        }

        if (codeLength != AuthSecurityPolicy.OtpLength)
        {
            throw new ArgumentOutOfRangeException(
                nameof(codeLength));
        }

        _secretKey = secretKey.ToArray();
        _codeLength = codeLength;
    }

    public string GenerateCode()
    {
        var code = new char[_codeLength];

        for (int i = 0; i < code.Length; i++)
        {
            code[i] = (char)('0' +
                RandomNumberGenerator.GetInt32(10));
        }

        return new string(code);
    }

    public byte[] GenerateCodeVerifier(
        Guid challengeId,
        Guid userId,
        string purpose,
        string code)
    {
        if (challengeId == Guid.Empty ||
            userId == Guid.Empty)
        {
            throw new ArgumentException(
                "Invalid challenge or user ID.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(purpose);

        if (!IsValidCode(code))
        {
            throw new ArgumentException(
                "Invalid OTP format.",
                nameof(code));
        }

        var payload = string.Concat(
            challengeId.ToString("N"), ":",
            userId.ToString("N"), ":",
            purpose.Length.ToString(
                CultureInfo.InvariantCulture), ":",
            purpose, ":",
            code);

        return HMACSHA256.HashData(
            _secretKey,
            Encoding.UTF8.GetBytes(payload));
    }

    public bool VerifyCode(
        Guid challengeId,
        Guid userId,
        string purpose,
        string code,
        byte[] expectedVerifier)
    {
        if (expectedVerifier is not { Length: 32 } ||
            challengeId == Guid.Empty ||
            userId == Guid.Empty ||
            string.IsNullOrWhiteSpace(purpose) ||
            !IsValidCode(code))
        {
            return false;
        }

        var actualVerifier = GenerateCodeVerifier(
            challengeId,
            userId,
            purpose,
            code);

        return CryptographicOperations.FixedTimeEquals(
            actualVerifier,
            expectedVerifier);
    }

    private bool IsValidCode(string? code)
    {
        return code is not null &&
               code.Length == _codeLength &&
               code.All(character =>
                   character >= '0' &&
                   character <= '9');
    }
}
