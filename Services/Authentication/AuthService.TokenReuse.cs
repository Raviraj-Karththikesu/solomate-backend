namespace Solo_Mate_backend.Services.Authentication;

public sealed partial class AuthService
{
    private async Task<int> StageSessionFamilyRevocationAsync(
        Guid userId,
        Guid tokenFamilyId,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (userId == Guid.Empty ||
            tokenFamilyId == Guid.Empty)
        {
            throw AuthServiceException.InvalidToken();
        }

        var familySessions =
            await _sessions.GetByTokenFamilyIdAsync(
                userId,
                tokenFamilyId,
                cancellationToken);

        var now = UtcNow;

        var revokedCount = 0;

        foreach (var session in familySessions)
        {
            if (session.UserId != userId ||
                session.TokenFamilyId != tokenFamilyId)
            {
                throw AuthServiceException.AccessDenied();
            }

            if (!session.RevokedAt.HasValue)
            {
                session.RevokedAt = now;

                revokedCount++;
            }
        }

        return revokedCount;
    }

    private async Task StageRefreshTokenReuseAsync(
        Guid userId,
        Guid tokenFamilyId,
        CancellationToken cancellationToken)
    {
        await StageSessionFamilyRevocationAsync(
            userId,
            tokenFamilyId,
            cancellationToken);

        await StageAuditEventAsync(
            userId,
            AuthConstants.AuditEvents.TokenReuse,
            AuthConstants.AuditResults.Success,
            cancellationToken);
    }
}
