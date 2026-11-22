using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.DTOs.Authentication;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Services.Authentication;

public sealed partial class AuthService
{
    private async Task<RefreshRotationResult>
        RotateRefreshTokenInternalAsync(
            RefreshTokenRequestDto request,
            CancellationToken cancellationToken)
    {
        ValidateRequest(request);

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

        var existingTokenHash =
            _tokenSecurity.HashToken(
                request.RefreshToken);

        AuthServiceException? rateLimitRejection = null;

        try
        {
            await EnforceRefreshRateLimitAsync(
                existingTokenHash,
                cancellationToken);
        }
        catch (AuthServiceException exception)
            when (exception.ErrorCode ==
                  AuthErrorCode.RateLimitExceeded)
        {
            rateLimitRejection = exception;
        }

        try
        {
            var rotationResult = await ExecuteRefreshTransactionWithRetryAsync<RefreshRotationResult?>(
                async transactionCancellationToken =>
                {
                    var existingSession =
                        await _sessions.GetFreshByTokenHashAsync(
                            existingTokenHash,
                            transactionCancellationToken);

                    if (existingSession is null)
                    {
                        if (rateLimitRejection is not null)
                        {
                            throw rateLimitRejection;
                        }

                        throw AuthServiceException.InvalidToken();
                    }

                    var now = UtcNow;

                    if (existingSession.ExpiresAt <= now)
                    {
                        if (rateLimitRejection is not null)
                        {
                            throw rateLimitRejection;
                        }

                        throw AuthServiceException.InvalidToken();
                    }

                    if (existingSession.ReplacedBySessionId.HasValue)
                    {
                        var reuseUser =
                            await _users.GetFreshByIdAsync(
                                existingSession.UserId,
                                transactionCancellationToken);

                        if (reuseUser is null)
                        {
                            throw AuthServiceException.InvalidToken();
                        }

                        var reuseTime = UtcNow;

                        reuseUser.UpdatedAt =
                            reuseUser.UpdatedAt.HasValue &&
                            reuseUser.UpdatedAt.Value >= reuseTime
                                ? reuseUser.UpdatedAt.Value.AddTicks(1)
                                : reuseTime;

                        await StageRefreshTokenReuseAsync(
                            existingSession.UserId,
                            existingSession.TokenFamilyId,
                            transactionCancellationToken);

                        // Return normally so revocation can commit.
                        return null;
                    }

                    if (rateLimitRejection is not null)
                    {
                        throw rateLimitRejection;
                    }

                    if (existingSession.RevokedAt.HasValue)
                    {
                        throw AuthServiceException.InvalidToken();
                    }

                    var user =
                        await _users.GetFreshByIdAsync(
                            existingSession.UserId,
                            transactionCancellationToken);

                    if (user is null ||
                        !user.IsActive ||
                        !user.IsEmailVerified)
                    {
                        throw AuthServiceException.InvalidToken();
                    }

                    var canonicalRole =
                        GetCanonicalRole(user.Role);

                    var replacementToken =
                        _tokenSecurity.GenerateRefreshToken();

                    var replacementHash =
                        _tokenSecurity.HashToken(
                            replacementToken);

                    if (replacementHash.Length != 32)
                    {
                        throw AuthServiceException
                            .OperationUnavailable();
                    }

                    var replacementSession =
                        new RefreshSession
                        {
                            SessionId = Guid.NewGuid(),

                            UserId = existingSession.UserId,

                            TokenHash = replacementHash,

                            TokenFamilyId =
                                existingSession.TokenFamilyId,

                            CreatedAt = now,

                            ExpiresAt =
                                existingSession.ExpiresAt,

                            RevokedAt = null,

                            ReplacedBySessionId = null,

                            DeviceMeta =
                                existingSession.DeviceMeta
                        };

                    await _sessions.AddAsync(
                        replacementSession,
                        transactionCancellationToken);

                    existingSession.RevokedAt = now;

                    existingSession.ReplacedBySessionId =
                        replacementSession.SessionId;

                    // Participate in user-level optimistic
                    // concurrency protection.

                    user.UpdatedAt =
                        user.UpdatedAt.HasValue &&
                        user.UpdatedAt.Value >= now
                            ? user.UpdatedAt.Value.AddTicks(1)
                            : now;

                    await StageAuditEventAsync(
                        user.UserId,
                        AuthConstants.AuditEvents.TokenRefresh,
                        AuthConstants.AuditResults.Success,
                        transactionCancellationToken);

                    return new RefreshRotationResult
                    {
                        UserId = user.UserId,

                        FullName = user.FullName,

                        Email = user.Email,

                        Role = canonicalRole,

                        IsEmailVerified =
                            user.IsEmailVerified,

                        SessionId =
                            replacementSession.SessionId,

                        TokenFamilyId =
                            replacementSession.TokenFamilyId,

                        RefreshToken =
                            replacementToken,

                        RefreshTokenExpiresAt =
                            replacementSession.ExpiresAt
                    };
                },
                cancellationToken);

            if (rotationResult is null)
            {
                // Family revocation has already committed.
                throw AuthServiceException.InvalidToken();
            }

            return rotationResult;
        }
        catch (DbUpdateConcurrencyException)
        {
            throw AuthServiceException.ConcurrencyConflict();
        }
        catch (DbUpdateException exception)
            when (AuthDatabaseConflictDetector
                .IsUniqueConstraintViolation(exception))
        {
            throw AuthServiceException.ConcurrencyConflict();
        }
    }

    private async Task<TResult>
        ExecuteRefreshTransactionWithRetryAsync<TResult>(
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
                // tracked entities before retrying.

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

    private sealed class RefreshRotationResult
    {
        public required Guid UserId { get; init; }

        public required string FullName { get; init; }

        public required string Email { get; init; }

        public required string Role { get; init; }

        public required bool IsEmailVerified { get; init; }

        public required Guid SessionId { get; init; }

        public required Guid TokenFamilyId { get; init; }

        public required string RefreshToken { get; init; }

        public required DateTime RefreshTokenExpiresAt
            { get; init; }
    }
}
