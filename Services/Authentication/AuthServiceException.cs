namespace Solo_Mate_backend.Services.Authentication;

public enum AuthErrorCode
{
    ValidationFailed = 1,
    InvalidCredentials = 2,
    InvalidVerificationCode = 3,
    VerificationExpired = 4,
    VerificationRequired = 5,
    InvalidToken = 6,
    RateLimitExceeded = 7,
    ConcurrencyConflict = 8,
    OperationUnavailable = 9,
    AccessDenied = 10,
    InvalidRequest = 11
}

public sealed class AuthServiceException : Exception
{
    public AuthErrorCode ErrorCode { get; }

    public TimeSpan? RetryAfter { get; }

    private AuthServiceException(
        AuthErrorCode errorCode,
        string message,
        TimeSpan? retryAfter = null)
        : base(message)
    {
        ErrorCode = errorCode;
        RetryAfter = retryAfter;
    }

    public static AuthServiceException ValidationFailed()
    {
        return new AuthServiceException(
            AuthErrorCode.ValidationFailed,
            "The supplied information is invalid.");
    }

    public static AuthServiceException InvalidCredentials()
    {
        return new AuthServiceException(
            AuthErrorCode.InvalidCredentials,
            "Invalid email or password.");
    }

    public static AuthServiceException InvalidVerificationCode()
    {
        return new AuthServiceException(
            AuthErrorCode.InvalidVerificationCode,
            "Invalid verification code.");
    }

    public static AuthServiceException VerificationExpired()
    {
        return new AuthServiceException(
            AuthErrorCode.VerificationExpired,
            "The verification request is no longer valid.");
    }

    public static AuthServiceException VerificationRequired()
    {
        return new AuthServiceException(
            AuthErrorCode.VerificationRequired,
            "Email verification is required.");
    }

    public static AuthServiceException InvalidToken()
    {
        return new AuthServiceException(
            AuthErrorCode.InvalidToken,
            "The supplied token is invalid or expired.");
    }

    public static AuthServiceException RateLimitExceeded(
        TimeSpan retryAfter)
    {
        if (retryAfter <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(retryAfter));
        }

        return new AuthServiceException(
            AuthErrorCode.RateLimitExceeded,
            "Too many requests. Please try again later.",
            retryAfter);
    }

    public static AuthServiceException ConcurrencyConflict()
    {
        return new AuthServiceException(
            AuthErrorCode.ConcurrencyConflict,
            "The operation could not be completed.");
    }

    public static AuthServiceException OperationUnavailable()
    {
        return new AuthServiceException(
            AuthErrorCode.OperationUnavailable,
            "This operation is temporarily unavailable.");
    }

    public static AuthServiceException AccessDenied()
    {
        return new AuthServiceException(
            AuthErrorCode.AccessDenied,
            "Access denied.");
    }

    public static AuthServiceException InvalidRequest()
    {
        return new AuthServiceException(
            AuthErrorCode.InvalidRequest,
            "The supplied request is invalid.");
    }
}
