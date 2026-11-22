using Solo_Mate_backend.Interfaces.Services.Authentication;

namespace Solo_Mate_backend.Services.Authentication;

public sealed partial class AuthService
{
    private async Task EnforcePasswordRecoveryRateLimitAsync(
        string normalizedEmail,
        CancellationToken cancellationToken)
    {
        var ipAddressKey =
            _requestContext.GetRequiredIpAddressKey();

        var user =
            await _users.GetReadOnlyByNormalizedEmailAsync(
                normalizedEmail,
                cancellationToken);

        await EnforceRateLimitAsync(
            new AuthRateLimitRequest
            {
                Operation =
                    AuthRateLimitOperation.ForgotPassword,

                UserId = user?.UserId,

                DestinationKey =
                    AuthRateLimitKeyFactory
                        .CreateDestinationKey(normalizedEmail),

                IpAddressKey = ipAddressKey
            },
            cancellationToken);
    }

    private async Task EnforcePasswordResetRateLimitAsync(
        byte[] tokenHash,
        CancellationToken cancellationToken)
    {
        var ipAddressKey =
            _requestContext.GetRequiredIpAddressKey();

        var resetToken =
            await _resetTokens.GetReadOnlyByTokenHashAsync(
                tokenHash,
                cancellationToken);

        Guid? userId = null;

        string? destinationKey = null;

        if (resetToken is not null &&
            resetToken.Purpose ==
                AuthConstants.Purposes.PasswordReset)
        {
            userId = resetToken.UserId;

            var user =
                await _users.GetReadOnlyByIdAsync(
                    resetToken.UserId,
                    cancellationToken);

            if (user is not null &&
                !string.IsNullOrWhiteSpace(user.Email))
            {
                destinationKey =
                    AuthRateLimitKeyFactory
                        .CreateDestinationKey(user.Email);
            }
        }

        await EnforceRateLimitAsync(
            new AuthRateLimitRequest
            {
                Operation =
                    AuthRateLimitOperation.ResetPassword,

                UserId = userId,

                DestinationKey = destinationKey,

                IpAddressKey = ipAddressKey
            },
            cancellationToken);
    }
}
