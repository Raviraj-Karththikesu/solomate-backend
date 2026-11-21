namespace Solo_Mate_backend.Interfaces.Services.Authentication;

public interface IAuthRateLimiter
{
    Task<AuthRateLimitResult> AcquireAsync(
        AuthRateLimitRequest request,
        CancellationToken cancellationToken = default);
}

public enum AuthRateLimitOperation
{
    Registration = 1,
    Login = 2,
    VerifyEmailOtp = 3,
    ResendOtp = 4,
    ForgotPassword = 5,
    VerifyRecoveryOtp = 6,
    ResetPassword = 7,
    RefreshToken = 8,
    GoogleSignIn = 9,
    Logout = 10
}

public sealed class AuthRateLimitRequest
{
    public required AuthRateLimitOperation Operation
        { get; init; }

    public Guid? UserId { get; init; }

    public string? DestinationKey { get; init; }

    public Guid? SessionFamilyId { get; init; }

    public string? IpAddressKey { get; init; }
}

public sealed class AuthRateLimitResult
{
    public bool IsAllowed { get; init; }

    public TimeSpan? RetryAfter { get; init; }
}
