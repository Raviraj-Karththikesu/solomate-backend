using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.DTOs.Authentication;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Interfaces.Services.Authentication;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Services.Authentication;

public sealed partial class AuthService
{
    public const string GoogleProvider = "GOOGLE";

    /// <summary>
    /// Google sign-in policy:
    /// * the ID token is verified by <see cref="IGoogleTokenValidator"/> (signature, issuer, audience,
    ///   expiry); without configured client IDs the validator fails closed (503);
    /// * Google must report the email as verified;
    /// * a known Google subject signs in to the account it is linked to;
    /// * otherwise an existing active Traveler account with the same email is linked, or a new
    ///   Traveler account is created. Provider and administrator accounts never sign in this way;
    /// * linking to an account whose email was never verified invalidates its password, so a
    ///   pre-registered password cannot be used to take over the account.
    /// </summary>
    private async Task<AuthResponseDto> GoogleSignInInternalAsync(
        GoogleSignInRequestDto request,
        string ipAddressKey,
        CancellationToken cancellationToken)
    {
        ValidateRequest(request);

        if (string.IsNullOrWhiteSpace(ipAddressKey))
        {
            throw AuthServiceException.OperationUnavailable();
        }

        var identity = await _googleValidator.ValidateAsync(request.IdToken, cancellationToken)
            ?? throw AuthServiceException.InvalidCredentials();

        if (string.IsNullOrWhiteSpace(identity.ProviderSubject) ||
            string.IsNullOrWhiteSpace(identity.Email) ||
            !identity.IsEmailVerified)
        {
            throw AuthServiceException.InvalidCredentials();
        }

        var normalizedEmail = NormalizeEmail(identity.Email);

        await EnforceRateLimitAsync(
            new AuthRateLimitRequest
            {
                Operation = AuthRateLimitOperation.Login,
                DestinationKey = Convert.ToHexString(
                    SHA256.HashData(Encoding.UTF8.GetBytes(normalizedEmail))),
                IpAddressKey = ipAddressKey
            },
            cancellationToken);

        try
        {
            return await _unitOfWork.ExecuteInTransactionAsync(
                async token =>
                {
                    var linked = await _externalIdentities.GetByProviderAndSubjectAsync(
                        GoogleProvider, identity.ProviderSubject, token);

                    User? user = linked is null
                        ? await _users.GetByNormalizedEmailAsync(normalizedEmail, token)
                        : await _users.GetFreshByIdAsync(linked.UserId, token);

                    var now = UtcNow;

                    if (user is null)
                    {
                        user = new User
                        {
                            UserId = Guid.NewGuid(),
                            FullName = DisplayName(identity),
                            Email = normalizedEmail,
                            // Unusable password: the account is entered through Google, or after a
                            // password reset the traveler chooses themselves.
                            PasswordHash = _passwordHasher.HashPassword(
                                _tokenSecurity.GenerateRefreshToken()),
                            Role = UserRole.Traveler,
                            IsEmailVerified = true,
                            IsActive = true,
                            CreatedAt = now,
                            UpdatedAt = now
                        };

                        await _users.AddAsync(user, token);
                    }
                    else
                    {
                        if (!user.IsActive || user.Role != UserRole.Traveler)
                        {
                            throw AuthServiceException.AccessDenied();
                        }

                        if (!user.IsEmailVerified)
                        {
                            // Google proves ownership of the email; whoever registered it with a
                            // password first must not keep that password.
                            user.PasswordHash = _passwordHasher.HashPassword(
                                _tokenSecurity.GenerateRefreshToken());
                            user.IsEmailVerified = true;
                        }

                        user.UpdatedAt = user.UpdatedAt.HasValue && user.UpdatedAt.Value >= now
                            ? user.UpdatedAt.Value.AddTicks(1)
                            : now;
                    }

                    if (linked is null)
                    {
                        await _externalIdentities.AddAsync(
                            new ExternalIdentity
                            {
                                UserId = user.UserId,
                                Provider = GoogleProvider,
                                ProviderSubject = identity.ProviderSubject,
                                LinkedAt = now
                            },
                            token);
                    }

                    var canonicalRole = GetCanonicalRole(user.Role);
                    var session = await StageNewRefreshSessionAsync(user, token);

                    await StageAuditEventAsync(
                        user.UserId,
                        AuthConstants.AuditEvents.Login,
                        AuthConstants.AuditResults.Success,
                        token);

                    var access = _jwtService.GenerateAccessToken(user, session.TokenFamilyId);

                    return CreateSessionResponse(
                        user, canonicalRole, access, session.RefreshToken, session.ExpiresAt);
                },
                cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw AuthServiceException.ConcurrencyConflict();
        }
    }

    private static string DisplayName(GoogleIdentityResult identity)
    {
        var name = identity.FullName?.Trim();
        if (!string.IsNullOrEmpty(name))
        {
            return name.Length > 150 ? name[..150] : name;
        }

        var local = identity.Email.Split('@')[0];
        return string.IsNullOrWhiteSpace(local) ? "Traveler" : local;
    }
}
