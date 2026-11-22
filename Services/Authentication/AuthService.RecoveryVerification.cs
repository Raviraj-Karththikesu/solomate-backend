using Solo_Mate_backend.Interfaces.Services.Authentication;
using Solo_Mate_backend.DTOs.Authentication;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Services.Authentication;

public sealed partial class AuthService
{
    private async Task<PasswordRecoveryResponseDto>
        VerifyRecoveryOtpInternalAsync(
            VerifyOtpRequestDto request,
            CancellationToken cancellationToken)
    {
        ValidateRequest(request);

        await EnforceOtpRateLimitAsync(
            AuthRateLimitOperation.VerifyRecoveryOtp,
            request.ChallengeId,
            cancellationToken);

        if (request.ChallengeId is not Guid challengeId ||
            challengeId == Guid.Empty)
        {
            throw AuthServiceException.InvalidVerificationCode();
        }

        var response =
            await ExecuteOtpTransactionWithRetryAsync
                <PasswordRecoveryResponseDto?>(
                async transactionCancellationToken =>
                {
                    var challenge =
                        await _challenges.GetFreshByIdAsync(
                            challengeId,
                            transactionCancellationToken);

                    if (challenge is null ||
                        challenge.Purpose !=
                            AuthConstants.Purposes.PasswordRecovery ||
                        challenge.Channel !=
                            AuthConstants.Channels.Email)
                    {
                        return null;
                    }

                    var user =
                        await _users.GetFreshByIdAsync(
                            challenge.UserId,
                            transactionCancellationToken);

                    if (user is null ||
                        !user.IsActive ||
                        !user.IsEmailVerified ||
                        string.IsNullOrWhiteSpace(
                            user.PasswordHash))
                    {
                        return null;
                    }

                    var now = UtcNow;

                    if (challenge.ConsumedAt.HasValue ||
                        challenge.ExpiresAt <= now ||
                        challenge.Attempts >=
                            AuthSecurityPolicy.MaximumOtpFailedAttempts)
                    {
                        return null;
                    }

                    var validOtp =
                        _otpSecurity.VerifyCode(
                            challenge.ChallengeId,
                            challenge.UserId,
                            challenge.Purpose,
                            request.Code,
                            challenge.CodeVerifierHash);

                    if (!validOtp)
                    {
                        challenge.Attempts++;

                        user.UpdatedAt =
                            user.UpdatedAt.HasValue &&
                            user.UpdatedAt.Value >= now
                                ? user.UpdatedAt.Value.AddTicks(1)
                                : now;

                        if (challenge.Attempts >=
                            AuthSecurityPolicy.MaximumOtpFailedAttempts)
                        {
                            challenge.ConsumedAt = now;
                        }

                        await StageAuditEventAsync(
                            user.UserId,
                            AuthConstants.AuditEvents
                                .PasswordRecoveryVerification,
                            AuthConstants.AuditResults.Failed,
                            transactionCancellationToken);

                        // Return normally so failed attempts
                        // are committed before rejection.

                        return null;
                    }

                    var previousTokens =
                        await _resetTokens
                            .GetUnusedByUserAndPurposeAsync(
                                user.UserId,
                                AuthConstants.Purposes.PasswordReset,
                                transactionCancellationToken);

                    foreach (var previousToken in previousTokens)
                    {
                        if (previousToken.UserId != user.UserId ||
                            previousToken.Purpose !=
                                AuthConstants.Purposes.PasswordReset)
                        {
                            throw AuthServiceException.AccessDenied();
                        }

                        if (!previousToken.UsedAt.HasValue)
                        {
                            previousToken.UsedAt = now;
                        }
                    }

                    var rawResetToken =
                        _tokenSecurity.GeneratePasswordResetToken();

                    var tokenHash =
                        _tokenSecurity.HashToken(rawResetToken);

                    if (tokenHash.Length != 32)
                    {
                        throw AuthServiceException
                            .OperationUnavailable();
                    }

                    var resetToken =
                        new PasswordResetToken
                        {
                            ResetId = Guid.NewGuid(),

                            UserId = user.UserId,

                            Purpose =
                                AuthConstants.Purposes.PasswordReset,

                            TokenHash = tokenHash,

                            RequestedAt = now,

                            ExpiresAt =
                                now.Add(
                                    AuthSecurityPolicy
                                        .PasswordResetTokenLifetime),

                            UsedAt = null
                        };

                    await _resetTokens.AddAsync(
                        resetToken,
                        transactionCancellationToken);

                    challenge.ConsumedAt = now;

                    // Participate in user-level optimistic
                    // concurrency protection.

                    user.UpdatedAt =
                        user.UpdatedAt.HasValue &&
                        user.UpdatedAt.Value >= now
                            ? user.UpdatedAt.Value.AddTicks(1)
                            : now;

                    await StageAuditEventAsync(
                        user.UserId,
                        AuthConstants.AuditEvents
                            .PasswordRecoveryVerification,
                        AuthConstants.AuditResults.Success,
                        transactionCancellationToken);

                    return new PasswordRecoveryResponseDto
                    {
                        ResetToken = rawResetToken,

                        ExpiresAt = resetToken.ExpiresAt
                    };
                },
                cancellationToken);

        if (response is null)
        {
            throw AuthServiceException.InvalidVerificationCode();
        }

        return response;
    }
}
