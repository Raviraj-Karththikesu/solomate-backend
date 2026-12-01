using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.DTOs.Authentication;

namespace Solo_Mate_backend.Services.Authentication;

public sealed partial class AuthService
{
    /// <summary>
    /// Signed-in password change. The caller must prove the current password;
    /// every other session of the account is revoked and the current one stays
    /// signed in. Throttled with the account-scoped session limiter.
    /// </summary>
    private async Task ChangePasswordInternalAsync(
        Guid authenticatedUserId,
        Guid authenticatedSessionFamilyId,
        ChangePasswordRequestDto request,
        CancellationToken cancellationToken)
    {
        ValidateRequest(request);

        if (!string.Equals(
                request.NewPassword,
                request.ConfirmPassword,
                StringComparison.Ordinal) ||
            string.Equals(
                request.NewPassword,
                request.CurrentPassword,
                StringComparison.Ordinal))
        {
            throw AuthServiceException.ValidationFailed();
        }

        await EnforceSessionAccountRateLimitAsync(
            authenticatedUserId,
            authenticatedSessionFamilyId,
            cancellationToken);

        var passwordPolicyResult =
            await _passwordPolicy.ValidateAsync(
                request.NewPassword,
                cancellationToken);

        if (!passwordPolicyResult.IsValid)
        {
            throw AuthServiceException.ValidationFailed();
        }

        var newPasswordHash =
            _passwordHasher.HashPassword(request.NewPassword);

        string? notificationEmail;

        try
        {
            notificationEmail =
                await ExecuteRefreshTransactionWithRetryAsync<string?>(
                    async transactionCancellationToken =>
                    {
                        var user =
                            await _users.GetFreshByIdAsync(
                                authenticatedUserId,
                                transactionCancellationToken);

                        if (user is null ||
                            !user.IsActive ||
                            string.IsNullOrWhiteSpace(user.PasswordHash))
                        {
                            throw AuthServiceException.AccessDenied();
                        }

                        if (!_passwordHasher.VerifyPassword(
                                request.CurrentPassword,
                                user.PasswordHash))
                        {
                            // 400, not 401: a 401 would make clients treat a mistyped current
                            // password as an expired session and sign the traveler out.
                            throw AuthServiceException.InvalidRequest();
                        }

                        var now = UtcNow;

                        user.PasswordHash = newPasswordHash;

                        user.UpdatedAt =
                            user.UpdatedAt.HasValue &&
                            user.UpdatedAt.Value >= now
                                ? user.UpdatedAt.Value.AddTicks(1)
                                : now;

                        var sessions =
                            await _sessions.GetUnrevokedByUserIdAsync(
                                user.UserId,
                                transactionCancellationToken);

                        foreach (var session in sessions)
                        {
                            if (session.UserId != user.UserId)
                            {
                                throw AuthServiceException.AccessDenied();
                            }

                            if (session.TokenFamilyId !=
                                    authenticatedSessionFamilyId &&
                                !session.RevokedAt.HasValue)
                            {
                                session.RevokedAt = now;
                            }
                        }

                        await StageAuditEventAsync(
                            user.UserId,
                            AuthConstants.AuditEvents.PasswordChange,
                            AuthConstants.AuditResults.Success,
                            transactionCancellationToken);

                        return user.Email;
                    },
                    cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw AuthServiceException.ConcurrencyConflict();
        }

        // The change is committed; email delivery must not affect the result.
        if (notificationEmail is not null)
        {
            _ = await SendPasswordChangedNotificationAfterCommitAsync(
                notificationEmail);
        }
    }

    private Task EnforceSessionAccountRateLimitAsync(
        Guid authenticatedUserId,
        Guid authenticatedSessionFamilyId,
        CancellationToken cancellationToken) =>
        EnforceLogoutRateLimitAsync(
            authenticatedUserId,
            authenticatedSessionFamilyId,
            cancellationToken);
}
