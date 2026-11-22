using Solo_Mate_backend.DTOs.Authentication;

namespace Solo_Mate_backend.Services.Authentication;

public sealed partial class AuthService
{
    private async Task ResetPasswordInternalAsync(
        ResetPasswordRequestDto request,
        CancellationToken cancellationToken)
    {
        ValidateRequest(request);

        if (!string.Equals(
                request.NewPassword,
                request.ConfirmPassword,
                StringComparison.Ordinal))
        {
            throw AuthServiceException.ValidationFailed();
        }

        if (request.ResetToken.Length != 43 ||
            !request.ResetToken.All(character =>
                (character >= 'A' && character <= 'Z') ||
                (character >= 'a' && character <= 'z') ||
                (character >= '0' && character <= '9') ||
                character == '-' ||
                character == '_'))
        {
            throw AuthServiceException.InvalidToken();
        }

        var tokenHash =
            _tokenSecurity.HashToken(request.ResetToken);

        await EnforcePasswordResetRateLimitAsync(
            tokenHash,
            cancellationToken);

        var existingToken =
            await _resetTokens.GetReadOnlyByTokenHashAsync(
                tokenHash,
                cancellationToken);

        if (existingToken is null ||
            existingToken.Purpose !=
                AuthConstants.Purposes.PasswordReset ||
            existingToken.UsedAt.HasValue ||
            existingToken.ExpiresAt <= UtcNow)
        {
            throw AuthServiceException.InvalidToken();
        }

        var expectedUserId = existingToken.UserId;

        var passwordPolicyResult =
            await _passwordPolicy.ValidateAsync(
                request.NewPassword,
                cancellationToken);

        if (!passwordPolicyResult.IsValid)
        {
            throw AuthServiceException.ValidationFailed();
        }

        var newPasswordHash =
            _passwordHasher.HashPassword(
                request.NewPassword);

        var notificationEmail =
            await ExecuteRefreshTransactionWithRetryAsync<string?>(
                async transactionCancellationToken =>
                {
                    var user =
                        await _users.GetFreshByIdAsync(
                            expectedUserId,
                            transactionCancellationToken);

                    if (user is null ||
                        !user.IsActive ||
                        !user.IsEmailVerified ||
                        string.IsNullOrWhiteSpace(
                            user.PasswordHash))
                    {
                        return null;
                    }

                    var resetToken =
                        await _resetTokens.GetFreshByTokenHashAsync(
                            tokenHash,
                            transactionCancellationToken);

                    var now = UtcNow;

                    if (resetToken is null ||
                        resetToken.UserId != user.UserId ||
                        resetToken.Purpose !=
                            AuthConstants.Purposes.PasswordReset ||
                        resetToken.UsedAt.HasValue ||
                        resetToken.ExpiresAt <= now)
                    {
                        return null;
                    }

                    user.PasswordHash = newPasswordHash;

                    user.UpdatedAt =
                        user.UpdatedAt.HasValue &&
                        user.UpdatedAt.Value >= now
                            ? user.UpdatedAt.Value.AddTicks(1)
                            : now;

                    resetToken.UsedAt = now;

                    var unusedTokens =
                        await _resetTokens
                            .GetUnusedByUserAndPurposeAsync(
                                user.UserId,
                                AuthConstants.Purposes.PasswordReset,
                                transactionCancellationToken);

                    foreach (var unusedToken in unusedTokens)
                    {
                        if (unusedToken.UserId != user.UserId ||
                            unusedToken.Purpose !=
                                AuthConstants.Purposes.PasswordReset)
                        {
                            throw AuthServiceException.AccessDenied();
                        }

                        if (!unusedToken.UsedAt.HasValue)
                        {
                            unusedToken.UsedAt = now;
                        }
                    }

                    var activeSessions =
                        await _sessions.GetUnrevokedByUserIdAsync(
                            user.UserId,
                            transactionCancellationToken);

                    foreach (var session in activeSessions)
                    {
                        if (session.UserId != user.UserId)
                        {
                            throw AuthServiceException.AccessDenied();
                        }

                        if (!session.RevokedAt.HasValue)
                        {
                            session.RevokedAt = now;
                        }
                    }

                    var recoveryChallenges =
                        await _challenges
                            .GetUnconsumedByUserAndPurposeAsync(
                                user.UserId,
                                AuthConstants.Purposes.PasswordRecovery,
                                transactionCancellationToken);

                    foreach (var challenge in recoveryChallenges)
                    {
                        if (challenge.UserId != user.UserId ||
                            challenge.Purpose !=
                                AuthConstants.Purposes.PasswordRecovery)
                        {
                            throw AuthServiceException.AccessDenied();
                        }

                        if (!challenge.ConsumedAt.HasValue)
                        {
                            challenge.ConsumedAt = now;
                        }
                    }

                    await StageAuditEventAsync(
                        user.UserId,
                        AuthConstants.AuditEvents.PasswordReset,
                        AuthConstants.AuditResults.Success,
                        transactionCancellationToken);

                    return user.Email;
                },
                cancellationToken);

        if (notificationEmail is null)
        {
            throw AuthServiceException.InvalidToken();
        }

        // Password reset has already committed.
        // Email delivery must not run inside the transaction.

        _ = await SendPasswordChangedNotificationAfterCommitAsync(
            notificationEmail);
    }
}
