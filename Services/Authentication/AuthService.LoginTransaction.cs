using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.DTOs.Authentication;
using Solo_Mate_backend.Interfaces.Services.Authentication;

namespace Solo_Mate_backend.Services.Authentication;

public sealed partial class AuthService
{
    private async Task<LoginTransactionResult>
        CompleteLoginInternalAsync(
            LoginRequestDto request,
            string dummyPasswordHash,
            string ipAddressKey,
            CancellationToken cancellationToken)
    {
        var validatedUser =
            await ValidateLoginCredentialsAsync(
                request,
                dummyPasswordHash,
                ipAddressKey,
                cancellationToken);

        var userId = validatedUser.UserId;

        var verifiedPasswordHash =
            validatedUser.PasswordHash
            ?? throw AuthServiceException.InvalidCredentials();

        var originalVersion =
            validatedUser.RowVersion.ToArray();



        string? upgradedPasswordHash = null;

        if (_passwordHasher.NeedsRehash(
                verifiedPasswordHash))
        {
            upgradedPasswordHash =
                _passwordHasher.HashPassword(
                    request.Password);
        }

        try
        {
            return await _unitOfWork.ExecuteInTransactionAsync(
                async transactionCancellationToken =>
                {
                    var user =
                        await _users.GetFreshByIdAsync(
                            userId,
                            transactionCancellationToken);

                    if (user is null ||
                        !user.IsActive)
                    {
                        throw AuthServiceException
                            .InvalidCredentials();
                    }

                    if (!user.IsEmailVerified)
                    {
                        throw AuthServiceException
                            .VerificationRequired();
                    }

                    if (!string.Equals(
                            user.PasswordHash,
                            verifiedPasswordHash,
                            StringComparison.Ordinal))
                    {
                        throw AuthServiceException
                            .InvalidCredentials();
                    }

                    if (!user.RowVersion.SequenceEqual(
                            originalVersion))
                    {
                        throw AuthServiceException
                            .ConcurrencyConflict();
                    }

                    var canonicalRole =
                        GetCanonicalRole(user.Role);

                    if (upgradedPasswordHash is not null)
                    {
                        user.PasswordHash =
                            upgradedPasswordHash;
                    }

                    // Force a version-checked user update so
                    // session issuance participates in optimistic
                    // concurrency protection.

                    var now = UtcNow;

                    user.UpdatedAt = user.UpdatedAt.HasValue &&
                        user.UpdatedAt.Value >= now
                        ? user.UpdatedAt.Value.AddTicks(1)
                        : now;

                    var session =
                        await StageNewRefreshSessionAsync(
                            user,
                            transactionCancellationToken);

                    await StageAuditEventAsync(
                        user.UserId,
                        AuthConstants.AuditEvents.Login,
                        AuthConstants.AuditResults.Success,
                        transactionCancellationToken);

                    return new LoginTransactionResult
                    {
                        UserId = user.UserId,

                        FullName = user.FullName,

                        Email = user.Email,

                        Role = canonicalRole,

                        IsEmailVerified =
                            user.IsEmailVerified,

                        SessionId =
                            session.SessionId,

                        TokenFamilyId =
                            session.TokenFamilyId,

                        RefreshToken =
                            session.RefreshToken,

                        RefreshTokenExpiresAt =
                            session.ExpiresAt
                    };
                },
                cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw AuthServiceException.ConcurrencyConflict();
        }
    }

    private sealed class LoginTransactionResult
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
