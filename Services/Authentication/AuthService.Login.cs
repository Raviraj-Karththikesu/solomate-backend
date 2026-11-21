using System.Security.Cryptography;
using System.Text;
using Solo_Mate_backend.DTOs.Authentication;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Interfaces.Services.Authentication;

namespace Solo_Mate_backend.Services.Authentication;

public sealed partial class AuthService
{
    private async Task<User> ValidateLoginCredentialsAsync(
        LoginRequestDto request,
        string dummyPasswordHash,
        string ipAddressKey,
        CancellationToken cancellationToken)
    {
        ValidateRequest(request);

        if (string.IsNullOrWhiteSpace(dummyPasswordHash) ||
            string.IsNullOrWhiteSpace(ipAddressKey))
        {
            throw AuthServiceException.OperationUnavailable();
        }

        var normalizedEmail =
            NormalizeEmail(request.Email);

        var destinationKey = Convert.ToHexString(
            SHA256.HashData(
                Encoding.UTF8.GetBytes(normalizedEmail)));

        var user =
            await _users.GetReadOnlyByNormalizedEmailAsync(
                normalizedEmail,
                cancellationToken);

        await EnforceRateLimitAsync(
            new AuthRateLimitRequest
            {
                Operation = AuthRateLimitOperation.Login,

                UserId = user?.UserId,

                DestinationKey = destinationKey,

                IpAddressKey = ipAddressKey
            },
            cancellationToken);

        var hasStoredPassword =
            user is not null &&
            !string.IsNullOrWhiteSpace(user.PasswordHash);

        var hashToVerify = hasStoredPassword
            ? user!.PasswordHash!
            : dummyPasswordHash;

        var passwordMatches =
            _passwordHasher.VerifyPassword(
                request.Password,
                hashToVerify);

        if (user is null ||
            !hasStoredPassword ||
            !passwordMatches ||
            !user.IsActive)
        {
            throw AuthServiceException.InvalidCredentials();
        }

        if (!user.IsEmailVerified)
        {
            throw AuthServiceException.VerificationRequired();
        }

        // Reject unsupported account roles.
        _ = GetCanonicalRole(user.Role);

        return user;
    }
}
