using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Services.Authentication;

public sealed partial class AuthService
{
    private async Task<SessionCreationResult>
        StageNewRefreshSessionAsync(
            User user,
            CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(user);

        cancellationToken.ThrowIfCancellationRequested();

        if (user.UserId == Guid.Empty ||
            !user.IsActive ||
            !user.IsEmailVerified)
        {
            throw AuthServiceException.AccessDenied();
        }

        // Validate the supported account role.
        _ = GetCanonicalRole(user.Role);

        var now = UtcNow;

        var refreshToken =
            _tokenSecurity.GenerateRefreshToken();

        var tokenHash =
            _tokenSecurity.HashToken(refreshToken);

        if (tokenHash.Length != 32)
        {
            throw AuthServiceException.OperationUnavailable();
        }

        var session = new RefreshSession
        {
            SessionId = Guid.NewGuid(),

            UserId = user.UserId,

            TokenHash = tokenHash,

            TokenFamilyId = Guid.NewGuid(),

            CreatedAt = now,

            ExpiresAt = now.Add(
                AuthSecurityPolicy.RefreshTokenFamilyLifetime),

            RevokedAt = null,

            ReplacedBySessionId = null,

            DeviceMeta = null
        };

        await _sessions.AddAsync(
            session,
            cancellationToken);

        return new SessionCreationResult
        {
            SessionId = session.SessionId,

            TokenFamilyId = session.TokenFamilyId,

            RefreshToken = refreshToken,

            ExpiresAt = session.ExpiresAt
        };
    }

    private sealed class SessionCreationResult
    {
        public required Guid SessionId { get; init; }

        public required Guid TokenFamilyId { get; init; }

        public required string RefreshToken { get; init; }

        public required DateTime ExpiresAt { get; init; }
    }
}
