using System.Globalization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Solo_Mate_backend.Services.Authentication;

namespace Solo_Mate_backend.Controllers.Authentication;

internal static class AuthApiErrorMapper
{
    public static ObjectResult Map(
        AuthServiceException exception,
        HttpResponse response)
    {
        ArgumentNullException.ThrowIfNull(exception);
        ArgumentNullException.ThrowIfNull(response);

        var statusCode = exception.ErrorCode switch
        {
            AuthErrorCode.ValidationFailed =>
                StatusCodes.Status400BadRequest,

            AuthErrorCode.InvalidRequest =>
                StatusCodes.Status400BadRequest,

            AuthErrorCode.InvalidVerificationCode =>
                StatusCodes.Status400BadRequest,

            AuthErrorCode.VerificationExpired =>
                StatusCodes.Status400BadRequest,

            AuthErrorCode.InvalidCredentials =>
                StatusCodes.Status401Unauthorized,

            AuthErrorCode.InvalidToken =>
                StatusCodes.Status401Unauthorized,

            AuthErrorCode.VerificationRequired =>
                StatusCodes.Status403Forbidden,

            AuthErrorCode.AccessDenied =>
                StatusCodes.Status403Forbidden,

            AuthErrorCode.ConcurrencyConflict =>
                StatusCodes.Status409Conflict,

            AuthErrorCode.RateLimitExceeded =>
                StatusCodes.Status429TooManyRequests,

            AuthErrorCode.OperationUnavailable =>
                StatusCodes.Status503ServiceUnavailable,

            _ => StatusCodes.Status500InternalServerError
        };

        var title = statusCode switch
        {
            400 => "Invalid authentication request",
            401 => "Authentication failed",
            403 => "Access denied",
            409 => "Request conflict",
            429 => "Too many requests",
            503 => "Authentication unavailable",
            _ => "An unexpected error occurred"
        };

        var problem = new ProblemDetails
        {
            Status = statusCode,

            Title = title,

            Detail = exception.ErrorCode switch
            {
                AuthErrorCode.ValidationFailed =>
                    "The supplied information is invalid.",

                AuthErrorCode.InvalidRequest =>
                    "The supplied request is invalid.",

                AuthErrorCode.InvalidCredentials =>
                    "Invalid email or password.",

                AuthErrorCode.InvalidVerificationCode =>
                    "Invalid verification code.",

                AuthErrorCode.VerificationExpired =>
                    "The verification request is no longer valid.",

                AuthErrorCode.VerificationRequired =>
                    "Email verification is required.",

                AuthErrorCode.InvalidToken =>
                    "The supplied token is invalid or expired.",

                AuthErrorCode.AccessDenied =>
                    "Access denied.",

                AuthErrorCode.ConcurrencyConflict =>
                    "The operation could not be completed.",

                AuthErrorCode.RateLimitExceeded =>
                    "Too many requests. Please try again later.",

                AuthErrorCode.OperationUnavailable =>
                    "This operation is temporarily unavailable.",

                _ =>
                    "The request could not be completed."
            }
        };

        problem.Extensions["code"] =
            statusCode ==
                StatusCodes.Status500InternalServerError
                    ? "InternalError"
                    : exception.ErrorCode.ToString();

        if (statusCode ==
                StatusCodes.Status429TooManyRequests &&
            exception.RetryAfter is TimeSpan retryAfter &&
            retryAfter > TimeSpan.Zero)
        {
            var retrySeconds = Math.Max(
                1L,
                (long)Math.Ceiling(
                    retryAfter.TotalSeconds));

            response.Headers["Retry-After"] =
                retrySeconds.ToString(
                    CultureInfo.InvariantCulture);

            problem.Extensions["retryAfterSeconds"] =
                retrySeconds;
        }

        response.Headers["Cache-Control"] = "no-store";

        var result = new ObjectResult(problem)
        {
            StatusCode = statusCode
        };

        result.ContentTypes.Add(
            "application/problem+json");

        return result;
    }
}
