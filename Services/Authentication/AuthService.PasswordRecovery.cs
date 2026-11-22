using System.Security.Cryptography;
using System.Text;
using Solo_Mate_backend.DTOs.Authentication;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Interfaces.Services.Authentication;

namespace Solo_Mate_backend.Services.Authentication;

public sealed partial class AuthService
{
    private async Task<PasswordRecoveryChallengeResponseDto>
        ForgotPasswordInternalAsync(
            ForgotPasswordRequestDto request,
            string ipAddressKey,
            CancellationToken cancellationToken)
    {
        ValidateRequest(request);

        if (string.IsNullOrWhiteSpace(ipAddressKey))
        {
            throw AuthServiceException.OperationUnavailable();
        }

        var normalizedEmail =
            NormalizeEmail(request.Email);

        await EnforcePasswordRecoveryRateLimitAsync(
            normalizedEmail,
            cancellationToken);

        var responseTime = UtcNow;

        var genericResponse =
            new PasswordRecoveryChallengeResponseDto
            {
                ChallengeId = Guid.NewGuid(),

                ExpiresAt = responseTime.Add(
                    AuthSecurityPolicy.OtpLifetime),

                ResendAvailableAt = responseTime.Add(
                    AuthSecurityPolicy.OtpResendCooldown)
            };

        var delivery =
            await ExecuteOtpTransactionWithRetryAsync
                <PasswordRecoveryDelivery?>(
                async transactionCancellationToken =>
                {
                    var user =
                        await _users.GetByNormalizedEmailAsync(
                            normalizedEmail,
                            transactionCancellationToken);

                    if (user is null ||
                        !user.IsActive ||
                        !user.IsEmailVerified ||
                        string.IsNullOrWhiteSpace(
                            user.PasswordHash))
                    {
                        return null;
                    }

                    var purpose =
                        AuthConstants.Purposes.PasswordRecovery;

                    var flowState =
                        await GetOtpFlowStateAsync(
                            user.UserId,
                            purpose,
                            transactionCancellationToken);

                    // Never recreate an existing recovery flow
                    // while the restart policy remains unapproved.

                    if (flowState.Status != OtpFlowStatus.NewFlow)
                    {
                        return null;
                    }

                    var now = UtcNow;

                    if (genericResponse.ExpiresAt <= now)
                    {
                        return null;
                    }

                    var otpCode =
                        _otpSecurity.GenerateCode();

                    var challenge =
                        new VerificationChallenge
                        {
                            ChallengeId =
                                genericResponse.ChallengeId,

                            UserId = user.UserId,

                            Purpose = purpose,

                            Channel =
                                AuthConstants.Channels.Email,

                            DestinationMasked =
                                MaskEmail(user.Email),

                            CodeVerifierHash =
                                _otpSecurity.GenerateCodeVerifier(
                                    genericResponse.ChallengeId,
                                    user.UserId,
                                    purpose,
                                    otpCode),

                            SentAt = responseTime,

                            ExpiresAt = genericResponse.ExpiresAt,

                            Attempts = 0,

                            ResendCount = 0,

                            ConsumedAt = null
                        };

                    await _challenges.AddAsync(
                        challenge,
                        transactionCancellationToken);

                    // Participate in optimistic concurrency
                    // protection for simultaneous recovery starts.

                    user.UpdatedAt =
                        user.UpdatedAt.HasValue &&
                        user.UpdatedAt.Value >= now
                            ? user.UpdatedAt.Value.AddTicks(1)
                            : now;

                    await StageAuditEventAsync(
                        user.UserId,
                        AuthConstants.AuditEvents.PasswordRecovery,
                        AuthConstants.AuditResults.Success,
                        transactionCancellationToken);

                    return new PasswordRecoveryDelivery
                    {
                        Email = user.Email,

                        OtpCode = otpCode,

                        ExpiresAt = challenge.ExpiresAt,

                        Response =
                            new PasswordRecoveryChallengeResponseDto
                            {
                                ChallengeId =
                                    challenge.ChallengeId,

                                ExpiresAt =
                                    challenge.ExpiresAt,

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
            return genericResponse;
        }

        await _emailService.SendPasswordRecoveryOtpAsync(
            delivery.Email,
            delivery.OtpCode,
            delivery.ExpiresAt,
            cancellationToken);

        return genericResponse;
    }

    private sealed class PasswordRecoveryDelivery
    {
        public required string Email { get; init; }

        public required string OtpCode { get; init; }

        public required DateTime ExpiresAt { get; init; }

        public required PasswordRecoveryChallengeResponseDto
            Response { get; init; }
    }
}
