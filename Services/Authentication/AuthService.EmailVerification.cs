using Solo_Mate_backend.Interfaces.Services.Authentication;
using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.DTOs.Authentication;

namespace Solo_Mate_backend.Services.Authentication;

public sealed partial class AuthService
{
    private async Task VerifyEmailInternalAsync(
        VerifyOtpRequestDto request,
        CancellationToken cancellationToken)
    {
        ValidateRequest(request);

        await EnforceOtpRateLimitAsync(
            AuthRateLimitOperation.VerifyEmailOtp,
            request.ChallengeId,
            cancellationToken);

        if (request.ChallengeId is not Guid challengeId ||
            challengeId == Guid.Empty)
        {
            throw AuthServiceException.InvalidRequest();
        }

        EmailVerificationOutcome outcome;

        try
        {
            outcome =
                await ExecuteOtpTransactionWithRetryAsync(
                    async transactionCancellationToken =>
                    {
                        var challenge =
                            await _challenges.GetFreshByIdAsync(
                                challengeId,
                                transactionCancellationToken);

                        if (challenge is null ||
                            challenge.Purpose !=
                                AuthConstants.Purposes.EmailVerification ||
                            challenge.Channel !=
                                AuthConstants.Channels.Email)
                        {
                            return EmailVerificationOutcome.Invalid;
                        }

                        var user =
                            await _users.GetFreshByIdAsync(
                                challenge.UserId,
                                transactionCancellationToken);

                        if (user is null ||
                            !user.IsActive ||
                            user.IsEmailVerified)
                        {
                            return EmailVerificationOutcome.Invalid;
                        }

                        var now = UtcNow;

                        if (challenge.ConsumedAt.HasValue)
                        {
                            return EmailVerificationOutcome.Invalid;
                        }

                        if (challenge.Attempts >=
                            AuthSecurityPolicy.MaximumOtpFailedAttempts)
                        {
                            return EmailVerificationOutcome.Invalid;
                        }

                        if (challenge.ExpiresAt <= now)
                        {
                            return EmailVerificationOutcome.Invalid;
                        }

                        var isValid =
                            _otpSecurity.VerifyCode(
                                challenge.ChallengeId,
                                challenge.UserId,
                                challenge.Purpose,
                                request.Code,
                                challenge.CodeVerifierHash);

                        if (!isValid)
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
                                AuthConstants.AuditEvents.EmailVerification,
                                AuthConstants.AuditResults.Failed,
                                transactionCancellationToken);

                            return EmailVerificationOutcome.Invalid;
                        }

                        challenge.ConsumedAt = now;

                        user.IsEmailVerified = true;

                        user.UpdatedAt =
                            user.UpdatedAt.HasValue &&
                            user.UpdatedAt.Value >= now
                                ? user.UpdatedAt.Value.AddTicks(1)
                                : now;

                        await StageAuditEventAsync(
                            user.UserId,
                            AuthConstants.AuditEvents.EmailVerification,
                            AuthConstants.AuditResults.Success,
                            transactionCancellationToken);

                        return EmailVerificationOutcome.Success;
                    },
                    cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw AuthServiceException.ConcurrencyConflict();
        }

        if (outcome != EmailVerificationOutcome.Success)
        {
            throw AuthServiceException.InvalidVerificationCode();
        }
    }

    private async Task<TResult>
        ExecuteOtpTransactionWithRetryAsync<TResult>(
            Func<CancellationToken, Task<TResult>> operation,
            CancellationToken cancellationToken)
    {
        const int maximumRetries = 3;

        for (var attempt = 0; ; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                return await _unitOfWork
                    .ExecuteInTransactionAsync(
                        operation,
                        cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
                when (attempt < maximumRetries)
            {
                // The Unit of Work must roll back and clear
                // tracked entities before the next attempt.

                await Task.Delay(
                    TimeSpan.FromMilliseconds(
                        25 * (attempt + 1)),
                    cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                throw AuthServiceException.ConcurrencyConflict();
            }
        }
    }

    private enum EmailVerificationOutcome
    {
        Invalid = 0,
        Success = 1
    }
}
