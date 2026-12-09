using System.Security.Cryptography;
using System.Text;
using Solo_Mate_backend.DTOs.Authentication;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Interfaces.Services.Authentication;

namespace Solo_Mate_backend.Services.Authentication;

public sealed partial class AuthService
{
    private async Task<OtpChallengeResponseDto>
        RegisterInternalAsync(
            RegisterRequestDto request,
            CancellationToken cancellationToken)
    {
        ValidateRequest(request);

        var normalizedEmail = NormalizeEmail(request.Email);

        var destinationKey = Convert.ToHexString(
            SHA256.HashData(
                Encoding.UTF8.GetBytes(normalizedEmail)));

        await EnforceRateLimitAsync(
            new AuthRateLimitRequest
            {
                Operation =
                    AuthRateLimitOperation.Registration,

                DestinationKey = destinationKey,

                IpAddressKey =
                    _requestContext.GetRequiredIpAddressKey()
            },
            cancellationToken);

        if (!string.Equals(
                request.Password,
                request.ConfirmPassword,
                StringComparison.Ordinal))
        {
            throw AuthServiceException.ValidationFailed();
        }

        var passwordPolicyResult =
            await _passwordPolicy.ValidateAsync(
                request.Password,
                cancellationToken);

        if (!passwordPolicyResult.IsValid)
        {
            throw AuthServiceException.ValidationFailed();
        }

        var passwordHash =
            _passwordHasher.HashPassword(request.Password);

        var email = request.Email.Trim();

        var registration =
            await ExecuteRegistrationTransactionAsync<RegistrationDelivery?>(
                normalizedEmail,
                async transactionCancellationToken =>
                {
                    var existingUser =
                        await _users.GetByNormalizedEmailAsync(
                            normalizedEmail,
                            transactionCancellationToken);

                    if (existingUser is not null)
                    {
                        return null;
                    }

                    var now = UtcNow;

                    var user = new User
                    {
                        UserId = Guid.NewGuid(),

                        FullName = request.FullName.Trim(),

                        Email = email,

                        PasswordHash = passwordHash,

                        Role = request.AccountType == "ServiceProvider"
                            ? UserRole.ServiceProvider
                            : UserRole.Traveler,

                        IsEmailVerified = false,

                        IsActive = true,

                        CreatedAt = now,

                        UpdatedAt = now
                    };

                    await _users.AddAsync(
                        user,
                        transactionCancellationToken);

                    var challengeId = Guid.NewGuid();

                    var otpCode =
                        _otpSecurity.GenerateCode();

                    var purpose =
                        AuthConstants.Purposes.EmailVerification;

                    var verifier =
                        _otpSecurity.GenerateCodeVerifier(
                            challengeId,
                            user.UserId,
                            purpose,
                            otpCode);

                    var challenge =
                        new VerificationChallenge
                        {
                            ChallengeId = challengeId,

                            UserId = user.UserId,

                            Purpose = purpose,

                            Channel =
                                AuthConstants.Channels.Email,

                            DestinationMasked =
                                MaskEmail(email),

                            CodeVerifierHash = verifier,

                            SentAt = now,

                            ExpiresAt =
                                now.Add(
                                    AuthSecurityPolicy.OtpLifetime),

                            Attempts = 0,

                            ResendCount = 0,

                            ConsumedAt = null
                        };

                    await _challenges.AddAsync(
                        challenge,
                        transactionCancellationToken);

                    await StageAuditEventAsync(
                        user.UserId,
                        AuthConstants.AuditEvents.Registration,
                        AuthConstants.AuditResults.Success,
                        transactionCancellationToken);

                    var response =
                        new OtpChallengeResponseDto
                        {
                            ChallengeId =
                                challenge.ChallengeId,

                            Purpose =
                                challenge.Purpose,

                            Channel =
                                challenge.Channel,

                            DestinationMasked =
                                challenge.DestinationMasked,

                            ExpiresAt =
                                challenge.ExpiresAt,

                            ResendAvailableAt =
                                challenge.SentAt.Add(
                                    AuthSecurityPolicy
                                        .OtpResendCooldown)
                        };

                    return new RegistrationDelivery
                    {
                        Email = email,
                        OtpCode = otpCode,
                        ExpiresAt = challenge.ExpiresAt,
                        Response = response
                    };
                },
                cancellationToken);

        if (registration is null)
        {
            throw AuthServiceException.InvalidRequest();
        }

        await _emailService.SendChallengeAsync(
            false, registration.Response.ChallengeId, registration.Email,
            registration.OtpCode,
            registration.ExpiresAt,
            cancellationToken);

        return registration.Response;
    }

    private async Task<TResult>
        ExecuteRegistrationTransactionAsync<TResult>(
            string normalizedEmail,
            Func<CancellationToken, Task<TResult>> operation,
            CancellationToken cancellationToken)
    {
        try
        {
            return await _unitOfWork.ExecuteInTransactionAsync(
                operation,
                cancellationToken);
        }
        catch (Microsoft.EntityFrameworkCore.DbUpdateException exception)
            when (AuthDatabaseConflictDetector
                .IsConcurrencyConflict(exception))
        {
            throw AuthServiceException.ConcurrencyConflict();
        }
        catch (Microsoft.EntityFrameworkCore.DbUpdateException exception)
            when (AuthDatabaseConflictDetector
                .IsUniqueConstraintViolation(exception))
        {
            var emailExists =
                await _users.ExistsByNormalizedEmailAsync(
                    normalizedEmail,
                    cancellationToken);

            if (emailExists)
            {
                throw AuthServiceException.InvalidRequest();
            }

            throw AuthServiceException.ConcurrencyConflict();
        }
    }

    private sealed class RegistrationDelivery
    {
        public required string Email { get; init; }

        public required string OtpCode { get; init; }

        public required DateTime ExpiresAt { get; init; }

        public required OtpChallengeResponseDto Response
            { get; init; }
    }
}
