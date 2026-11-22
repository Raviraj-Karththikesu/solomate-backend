using System.ComponentModel.DataAnnotations;
using Solo_Mate_backend.DTOs.Authentication;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Interfaces.Repositories.Authentication;
using Solo_Mate_backend.Interfaces.Services.Authentication;

namespace Solo_Mate_backend.Services.Authentication;

public sealed partial class AuthService : IAuthService
{
    private readonly IAuthUserRepository _users;
    private readonly IVerificationChallengeRepository _challenges;
    private readonly IPasswordResetTokenRepository _resetTokens;
    private readonly IRefreshSessionRepository _sessions;
    private readonly IExternalIdentityRepository _externalIdentities;
    private readonly IAuthAuditEventRepository _auditEvents;
    private readonly IAuthUnitOfWork _unitOfWork;

    private readonly IPasswordHasher _passwordHasher;
    private readonly IPasswordPolicyService _passwordPolicy;
    private readonly IOtpSecurityService _otpSecurity;
    private readonly ITokenSecurityService _tokenSecurity;
    private readonly IAuthEmailService _emailService;
    private readonly IJwtTokenService _jwtService;
    private readonly IGoogleTokenValidator _googleValidator;
    private readonly IAuthRateLimiter _rateLimiter;
    private readonly TimeProvider _timeProvider;

    private readonly IAuthRequestContext _requestContext;

    public AuthService(
        IAuthUserRepository users,
        IVerificationChallengeRepository challenges,
        IPasswordResetTokenRepository resetTokens,
        IRefreshSessionRepository sessions,
        IExternalIdentityRepository externalIdentities,
        IAuthAuditEventRepository auditEvents,
        IAuthUnitOfWork unitOfWork,
        IPasswordHasher passwordHasher,
        IPasswordPolicyService passwordPolicy,
        IOtpSecurityService otpSecurity,
        ITokenSecurityService tokenSecurity,
        IAuthEmailService emailService,
        IJwtTokenService jwtService,
        IGoogleTokenValidator googleValidator,
        IAuthRateLimiter rateLimiter,
        TimeProvider timeProvider,
        IAuthRequestContext requestContext)
    {
        _users = users
            ?? throw new ArgumentNullException(nameof(users));

        _challenges = challenges
            ?? throw new ArgumentNullException(nameof(challenges));

        _resetTokens = resetTokens
            ?? throw new ArgumentNullException(nameof(resetTokens));

        _sessions = sessions
            ?? throw new ArgumentNullException(nameof(sessions));

        _externalIdentities = externalIdentities
            ?? throw new ArgumentNullException(nameof(externalIdentities));

        _auditEvents = auditEvents
            ?? throw new ArgumentNullException(nameof(auditEvents));

        _unitOfWork = unitOfWork
            ?? throw new ArgumentNullException(nameof(unitOfWork));

        _passwordHasher = passwordHasher
            ?? throw new ArgumentNullException(nameof(passwordHasher));

        _passwordPolicy = passwordPolicy
            ?? throw new ArgumentNullException(nameof(passwordPolicy));

        _otpSecurity = otpSecurity
            ?? throw new ArgumentNullException(nameof(otpSecurity));

        _tokenSecurity = tokenSecurity
            ?? throw new ArgumentNullException(nameof(tokenSecurity));

        _emailService = emailService
            ?? throw new ArgumentNullException(nameof(emailService));

        _jwtService = jwtService
            ?? throw new ArgumentNullException(nameof(jwtService));

        _googleValidator = googleValidator
            ?? throw new ArgumentNullException(nameof(googleValidator));

        _rateLimiter = rateLimiter
            ?? throw new ArgumentNullException(nameof(rateLimiter));

        _timeProvider = timeProvider
            ?? throw new ArgumentNullException(nameof(timeProvider));

        _requestContext = requestContext
            ?? throw new ArgumentNullException(nameof(requestContext));
    }

    private DateTime UtcNow =>
        _timeProvider.GetUtcNow().UtcDateTime;

    private static void ValidateRequest(object request)
    {
        if (request is null)
        {
            throw AuthServiceException.InvalidRequest();
        }

        var results = new List<ValidationResult>();

        var valid = Validator.TryValidateObject(
            request,
            new ValidationContext(request),
            results,
            validateAllProperties: true);

        if (!valid)
        {
            throw AuthServiceException.ValidationFailed();
        }
    }

    private static string NormalizeEmail(string email)
    {
        return email.Trim().ToUpperInvariant();
    }

    private static string GetCanonicalRole(UserRole role)
    {
        return role switch
        {
            UserRole.Traveler =>
                AuthConstants.Roles.Traveler,

            UserRole.SystemAdministrator =>
                AuthConstants.Roles.SystemAdministrator,

            UserRole.ServiceProvider =>
                AuthConstants.Roles.ServiceProvider,

            _ => throw AuthServiceException.AccessDenied()
        };
    }

    private static string MaskEmail(string email)
    {
        var separator = email.LastIndexOf('@');

        if (separator <= 0 ||
            separator == email.Length - 1)
        {
            return "***";
        }

        return $"{email[0]}***@{email[(separator + 1)..]}";
    }

    private Task StageAuditEventAsync(
        Guid? userId,
        string eventType,
        string result,
        CancellationToken cancellationToken)
    {
        return _auditEvents.AddAsync(
            new AuthAuditEvent
            {
                UserId = userId,
                EventType = eventType,
                Result = result,
                CreatedAt = UtcNow
            },
            cancellationToken);
    }

    private async Task EnforceRateLimitAsync(
        AuthRateLimitRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _rateLimiter.AcquireAsync(
            request,
            cancellationToken);

        if (!result.IsAllowed)
        {
            if (result.RetryAfter is TimeSpan retryAfter &&
                retryAfter > TimeSpan.Zero)
            {
                throw AuthServiceException.RateLimitExceeded(
                    retryAfter);
            }

            throw AuthServiceException.OperationUnavailable();
        }
    }

    public Task<OtpChallengeResponseDto> RegisterAsync(
        RegisterRequestDto request,
        CancellationToken cancellationToken = default)
    {
        throw AuthServiceException.OperationUnavailable();
    }

    public Task<AuthResponseDto> LoginAsync(
        LoginRequestDto request,
        CancellationToken cancellationToken = default)
    {
        throw AuthServiceException.OperationUnavailable();
    }

    public Task VerifyEmailAsync(
        VerifyOtpRequestDto request,
        CancellationToken cancellationToken = default)
    {
        throw AuthServiceException.OperationUnavailable();
    }

    public Task<OtpChallengeResponseDto> ResendOtpAsync(
        ResendOtpRequestDto request,
        CancellationToken cancellationToken = default)
    {
        throw AuthServiceException.OperationUnavailable();
    }

    public Task<PasswordRecoveryChallengeResponseDto> ForgotPasswordAsync(
        ForgotPasswordRequestDto request,
        CancellationToken cancellationToken = default)
    {
        throw AuthServiceException.OperationUnavailable();
    }

    public Task<PasswordRecoveryResponseDto>
        VerifyPasswordRecoveryOtpAsync(
            VerifyOtpRequestDto request,
            CancellationToken cancellationToken = default)
    {
        throw AuthServiceException.OperationUnavailable();
    }

    public Task ResetPasswordAsync(
        ResetPasswordRequestDto request,
        CancellationToken cancellationToken = default)
    {
        throw AuthServiceException.OperationUnavailable();
    }

    public Task<AuthResponseDto> RefreshTokenAsync(
        RefreshTokenRequestDto request,
        CancellationToken cancellationToken = default)
    {
        throw AuthServiceException.OperationUnavailable();
    }

    public Task<AuthResponseDto> GoogleSignInAsync(
        GoogleSignInRequestDto request,
        CancellationToken cancellationToken = default)
    {
        throw AuthServiceException.OperationUnavailable();
    }

    public Task LogoutAsync(
        Guid authenticatedUserId,
        LogoutRequestDto request,
        CancellationToken cancellationToken = default)
    {
        throw AuthServiceException.OperationUnavailable();
    }
}
