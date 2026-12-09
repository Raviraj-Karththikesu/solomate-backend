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

                    var issued =
                        await IssueOrReuseEmailChallengeAsync(
                            user,
                            AuthConstants.Purposes.PasswordRecovery,
                            genericResponse.ChallengeId,
                            UtcNow,
                            transactionCancellationToken);

                    if (issued is null)
                    {
                        return null;
                    }

                    if (issued.OtpCode is not null)
                    {
                        await StageAuditEventAsync(
                            user.UserId,
                            AuthConstants.AuditEvents.PasswordRecovery,
                            AuthConstants.AuditResults.Success,
                            transactionCancellationToken);
                    }

                    var challenge = issued.Challenge;

                    return new PasswordRecoveryDelivery
                    {
                        Email = user.Email,

                        OtpCode = issued.OtpCode,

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

        if (delivery.OtpCode is not null)
        {
            await _emailService.SendChallengeAsync(
                true, delivery.Response.ChallengeId, delivery.Email,
                delivery.OtpCode,
                delivery.ExpiresAt,
                cancellationToken);
        }

        // A pending flow keeps its challenge id so an already delivered code stays valid.
        // Ids are random either way, so this does not reveal whether the account exists.
        return delivery.Response;
    }

    private sealed class PasswordRecoveryDelivery
    {
        public required string Email { get; init; }

        public required string? OtpCode { get; init; }

        public required DateTime ExpiresAt { get; init; }

        public required PasswordRecoveryChallengeResponseDto
            Response { get; init; }
    }
}
