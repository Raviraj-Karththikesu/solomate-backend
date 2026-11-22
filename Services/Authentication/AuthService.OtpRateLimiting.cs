using Solo_Mate_backend.Interfaces.Services.Authentication;

namespace Solo_Mate_backend.Services.Authentication;

public sealed partial class AuthService
{
    private async Task EnforceOtpRateLimitAsync(
        AuthRateLimitOperation operation,
        Guid? challengeId,
        CancellationToken cancellationToken)
    {
        var ipAddressKey =
            _requestContext.GetRequiredIpAddressKey();

        Guid? userId = null;

        string? destinationKey = null;

        if (challengeId.HasValue &&
            challengeId.Value != Guid.Empty)
        {
            var challenge =
                await _challenges.GetReadOnlyByIdAsync(
                    challengeId.Value,
                    cancellationToken);

            if (challenge is not null)
            {
                var validPurpose = operation switch
                {
                    AuthRateLimitOperation.VerifyEmailOtp =>
                        challenge.Purpose ==
                            AuthConstants.Purposes.EmailVerification,

                    AuthRateLimitOperation.VerifyRecoveryOtp =>
                        challenge.Purpose ==
                            AuthConstants.Purposes.PasswordRecovery,

                    AuthRateLimitOperation.ResendOtp =>
                        challenge.Purpose ==
                            AuthConstants.Purposes.EmailVerification ||
                        challenge.Purpose ==
                            AuthConstants.Purposes.PasswordRecovery,

                    _ => false
                };

                if (validPurpose)
                {
                    userId = challenge.UserId;

                    var user =
                        await _users.GetReadOnlyByIdAsync(
                            challenge.UserId,
                            cancellationToken);

                    if (user is not null &&
                        !string.IsNullOrWhiteSpace(user.Email))
                    {
                        destinationKey =
                            AuthRateLimitKeyFactory
                                .CreateDestinationKey(user.Email);
                    }
                }
            }
        }

        await EnforceRateLimitAsync(
            new AuthRateLimitRequest
            {
                Operation = operation,

                UserId = userId,

                DestinationKey = destinationKey,

                IpAddressKey = ipAddressKey
            },
            cancellationToken);
    }
}
