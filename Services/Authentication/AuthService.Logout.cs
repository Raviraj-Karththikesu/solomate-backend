using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.DTOs.Authentication;

namespace Solo_Mate_backend.Services.Authentication;

public sealed partial class AuthService
{
    private async Task<bool> LogoutInternalAsync(
        Guid authenticatedUserId,
        Guid authenticatedSessionFamilyId,
        LogoutRequestDto request,
        CancellationToken cancellationToken)
    {
        ValidateRequest(request);

        if (authenticatedUserId == Guid.Empty ||
            authenticatedSessionFamilyId == Guid.Empty)
        {
            throw AuthServiceException.AccessDenied();
        }

        if (request.RefreshToken.Length != 43 ||
            !request.RefreshToken.All(character =>
                (character >= 'A' && character <= 'Z') ||
                (character >= 'a' && character <= 'z') ||
                (character >= '0' && character <= '9') ||
                character == '-' ||
                character == '_'))
        {
            throw AuthServiceException.InvalidToken();
        }

        await EnforceLogoutRateLimitAsync(
            authenticatedUserId,
            authenticatedSessionFamilyId,
            cancellationToken);

        var tokenHash =
            _tokenSecurity.HashToken(
                request.RefreshToken);

        try
        {
            return await ExecuteRefreshTransactionWithRetryAsync(
                async transactionCancellationToken =>
                {
                    var session =
                        await _sessions.GetFreshByTokenHashAsync(
                            tokenHash,
                            transactionCancellationToken);

                    if (session is null ||
                        session.UserId != authenticatedUserId ||
                        session.TokenFamilyId !=
                            authenticatedSessionFamilyId)
                    {
                        throw AuthServiceException.InvalidToken();
                    }

                    var user =
                        await _users.GetFreshByIdAsync(
                            authenticatedUserId,
                            transactionCancellationToken);

                    if (user is null)
                    {
                        throw AuthServiceException.AccessDenied();
                    }

                    var revokedCount =
                        await StageSessionFamilyRevocationAsync(
                            authenticatedUserId,
                            authenticatedSessionFamilyId,
                            transactionCancellationToken);

                    if (revokedCount == 0)
                    {
                        // The session family has already been revoked.
                        return true;
                    }

                    var now = UtcNow;

                    user.UpdatedAt =
                        user.UpdatedAt.HasValue &&
                        user.UpdatedAt.Value >= now
                            ? user.UpdatedAt.Value.AddTicks(1)
                            : now;

                    await StageAuditEventAsync(
                        authenticatedUserId,
                        AuthConstants.AuditEvents.Logout,
                        AuthConstants.AuditResults.Success,
                        transactionCancellationToken);

                    return true;
                },
                cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw AuthServiceException.ConcurrencyConflict();
        }
    }
}
