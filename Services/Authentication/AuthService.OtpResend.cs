using Solo_Mate_backend.Interfaces.Services.Authentication;
using Solo_Mate_backend.DTOs.Authentication;

namespace Solo_Mate_backend.Services.Authentication;

public sealed partial class AuthService
{
    private async Task<OtpChallengeResponseDto>
        ResendOtpInternalAsync(
            ResendOtpRequestDto request,
            CancellationToken cancellationToken)
    {
        ValidateRequest(request);

        await EnforceOtpRateLimitAsync(
            AuthRateLimitOperation.ResendOtp,
            request.ChallengeId,
            cancellationToken);

        if (request.ChallengeId is not Guid challengeId ||
            challengeId == Guid.Empty)
        {
            throw AuthServiceException.InvalidRequest();
        }

        var delivery =
            await ExecuteOtpTransactionWithRetryAsync<OtpResendDelivery?>(
                async transactionCancellationToken =>
                {
                    var challenge =
                        await _challenges.GetFreshByIdAsync(
                            challengeId,
                            transactionCancellationToken);

                    if (challenge is null)
                    {
                        return null;
                    }

                    if (challenge.Purpose !=
                        AuthConstants.Purposes.EmailVerification &&
                        challenge.Purpose !=
                        AuthConstants.Purposes.PasswordRecovery)
                    {
                        return null;
                    }

                    if (challenge.Channel !=
                        AuthConstants.Channels.Email)
                    {
                        return null;
                    }

                    var user =
                        await _users.GetFreshByIdAsync(
                            challenge.UserId,
                            transactionCancellationToken);

                    if (user is null || !user.IsActive)
                    {
                        return null;
                    }

                    if (challenge.Purpose ==
                            AuthConstants.Purposes.EmailVerification &&
                        user.IsEmailVerified)
                    {
                        return null;
                    }

                    if (challenge.Purpose ==
                            AuthConstants.Purposes.PasswordRecovery &&
                        (!user.IsEmailVerified ||
                         string.IsNullOrWhiteSpace(user.PasswordHash)))
                    {
                        return null;
                    }

                    if (challenge.ConsumedAt.HasValue)
                    {
                        return null;
                    }

                    if (challenge.Attempts >=
                        AuthSecurityPolicy.MaximumOtpFailedAttempts)
                    {
                        return null;
                    }

                    if (challenge.ResendCount >=
                        AuthSecurityPolicy.MaximumOtpResends)
                    {
                        return null;
                    }

                    var now = UtcNow;

                    var resendAvailableAt =
                        challenge.SentAt.Add(
                            AuthSecurityPolicy.OtpResendCooldown);

                    if (now < resendAvailableAt)
                    {
                        throw AuthServiceException.RateLimitExceeded(
                            resendAvailableAt - now);
                    }

                    string otpCode;

                    do
                    {
                        otpCode = _otpSecurity.GenerateCode();
                    }
                    while (_otpSecurity.VerifyCode(
                        challenge.ChallengeId,
                        challenge.UserId,
                        challenge.Purpose,
                        otpCode,
                        challenge.CodeVerifierHash));

                    challenge.CodeVerifierHash =
                        _otpSecurity.GenerateCodeVerifier(
                            challenge.ChallengeId,
                            challenge.UserId,
                            challenge.Purpose,
                            otpCode);

                    challenge.SentAt = now;

                    challenge.ExpiresAt =
                        now.Add(AuthSecurityPolicy.OtpLifetime);

                    challenge.ResendCount++;

                    user.UpdatedAt =
                        user.UpdatedAt.HasValue &&
                        user.UpdatedAt.Value >= now
                            ? user.UpdatedAt.Value.AddTicks(1)
                            : now;

                    // Preserve the existing failed-attempt counter.
                    // Do not reset challenge.Attempts.
                    // Do not create another challenge.

                    await StageAuditEventAsync(
                        user.UserId,
                        AuthConstants.AuditEvents.OtpResend,
                        AuthConstants.AuditResults.Success,
                        transactionCancellationToken);

                    return new OtpResendDelivery
                    {
                        Email = user.Email,
                        OtpCode = otpCode,
                        Purpose = challenge.Purpose,

                        Response = new OtpChallengeResponseDto
                        {
                            ChallengeId = challenge.ChallengeId,

                            Purpose = challenge.Purpose,

                            Channel = challenge.Channel,

                            DestinationMasked =
                                challenge.DestinationMasked,

                            ExpiresAt = challenge.ExpiresAt,

                            ResendAvailableAt =
                                challenge.SentAt.Add(
                                    AuthSecurityPolicy
                                        .OtpResendCooldown)
                        }
                    };
                },
                cancellationToken);

        if (delivery is null)
        {
            throw AuthServiceException.InvalidRequest();
        }

        if (delivery.Purpose ==
            AuthConstants.Purposes.EmailVerification)
        {
            await _emailService.SendChallengeAsync(
                false, delivery.Response.ChallengeId, delivery.Email,
                delivery.OtpCode,
                delivery.Response.ExpiresAt,
                cancellationToken);
        }
        else
        {
            await _emailService.SendChallengeAsync(
                true, delivery.Response.ChallengeId, delivery.Email,
                delivery.OtpCode,
                delivery.Response.ExpiresAt,
                cancellationToken);
        }

        return delivery.Response;
    }

    private sealed class OtpResendDelivery
    {
        public required string Email { get; init; }

        public required string OtpCode { get; init; }

        public required string Purpose { get; init; }

        public required OtpChallengeResponseDto Response
            { get; init; }
    }
}
