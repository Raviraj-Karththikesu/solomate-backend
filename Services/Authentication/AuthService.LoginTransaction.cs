using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.DTOs.Authentication;
using Solo_Mate_backend.Interfaces.Services.Authentication;

namespace Solo_Mate_backend.Services.Authentication;

public sealed partial class AuthService
{
    private async Task<AuthResponseDto>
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

                    var access = _jwtService.GenerateAccessToken(user, session.TokenFamilyId);
                    return CreateSessionResponse(user, canonicalRole, access,
                        session.RefreshToken, session.ExpiresAt);
                },
                cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw AuthServiceException.ConcurrencyConflict();
        }
    }
}
