using Solo_Mate_backend.DTOs.Authentication;
using Solo_Mate_backend.Interfaces.Services.Authentication;

namespace Solo_Mate_backend.Services.Authentication;

public sealed partial class AuthService
{
    public Task<OtpChallengeResponseDto> ResendVerificationAsync(
        ResendVerificationRequestDto request,
        CancellationToken cancellationToken = default)
    {
        return RunSessionOperationAsync(
            () => ResendVerificationInternalAsync(request, cancellationToken),
            cancellationToken);
    }

    private async Task<OtpChallengeResponseDto> ResendVerificationInternalAsync(
        ResendVerificationRequestDto request,
        CancellationToken cancellationToken)
    {
        ValidateRequest(request);

        var normalizedEmail = NormalizeEmail(request.Email);
        var existing = await _users.GetReadOnlyByNormalizedEmailAsync(normalizedEmail, cancellationToken);

        await EnforceRateLimitAsync(
            new AuthRateLimitRequest
            {
                Operation = AuthRateLimitOperation.ResendOtp,
                UserId = existing?.UserId,
                DestinationKey = AuthRateLimitKeyFactory.CreateDestinationKey(normalizedEmail),
                IpAddressKey = _requestContext.GetRequiredIpAddressKey()
            },
            cancellationToken);

        var responseTime = UtcNow;
        var genericResponse = new OtpChallengeResponseDto
        {
            ChallengeId = Guid.NewGuid(),
            Purpose = AuthConstants.Purposes.EmailVerification,
            Channel = AuthConstants.Channels.Email,
            DestinationMasked = MaskEmail(request.Email.Trim()),
            ExpiresAt = responseTime.Add(AuthSecurityPolicy.OtpLifetime),
            ResendAvailableAt = responseTime.Add(AuthSecurityPolicy.OtpResendCooldown)
        };

        var delivery = await ExecuteOtpTransactionWithRetryAsync<VerificationRestartDelivery?>(
            async transactionCancellationToken =>
            {
                var user = await _users.GetByNormalizedEmailAsync(normalizedEmail, transactionCancellationToken);
                if (user is null || !user.IsActive || user.IsEmailVerified)
                {
                    return null;
                }

                var issued = await IssueOrReuseEmailChallengeAsync(
                    user,
                    AuthConstants.Purposes.EmailVerification,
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
                        AuthConstants.AuditEvents.OtpResend,
                        AuthConstants.AuditResults.Success,
                        transactionCancellationToken);
                }

                var challenge = issued.Challenge;
                return new VerificationRestartDelivery
                {
                    Email = user.Email,
                    OtpCode = issued.OtpCode,
                    Response = new OtpChallengeResponseDto
                    {
                        ChallengeId = challenge.ChallengeId,
                        Purpose = challenge.Purpose,
                        Channel = challenge.Channel,
                        DestinationMasked = challenge.DestinationMasked,
                        ExpiresAt = challenge.ExpiresAt,
                        ResendAvailableAt = challenge.SentAt.Add(AuthSecurityPolicy.OtpResendCooldown)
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
                false, delivery.Response.ChallengeId, delivery.Email,
                delivery.OtpCode,
                delivery.Response.ExpiresAt,
                cancellationToken);
        }

        return delivery.Response;
    }

    private sealed class VerificationRestartDelivery
    {
        public required string Email { get; init; }

        public required string? OtpCode { get; init; }

        public required OtpChallengeResponseDto Response { get; init; }
    }
}
