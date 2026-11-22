using System.ComponentModel.DataAnnotations;
using Solo_Mate_backend.DTOs.Notifications;
using Solo_Mate_backend.Services.Notifications.Validation;

namespace Solo_Mate_backend.Services.Notifications.Policies;

public static class NotificationRetryPolicy
{
    public const int MaximumAttempts = 4;

    public static NotificationRetryDecisionDto Decide(
        int attemptNo,
        string errorCode,
        DateTime utcNow,
        DateTime expiresAt,
        double jitterFraction = 0,
        DateTime? retryAfter = null,
        bool confirmedInvalidToken = false)
    {
        if (attemptNo < 1 ||
            attemptNo > MaximumAttempts)
        {
            throw new ValidationException(
                "Invalid notification attempt number.");
        }

        NotificationValidator.ValidateUtc(
            utcNow, nameof(utcNow));

        NotificationValidator.ValidateUtc(
            expiresAt, nameof(expiresAt));

        NotificationValidator.ValidateRequiredText(
            errorCode, nameof(errorCode));

        if (!double.IsFinite(jitterFraction) ||
            jitterFraction < 0 ||
            jitterFraction > 0.20)
        {
            throw new ValidationException(
                "Retry jitter must be between 0 and 20 percent.");
        }

        if (retryAfter.HasValue)
        {
            NotificationValidator.ValidateUtc(
                retryAfter.Value, nameof(retryAfter));
        }

        // Provider error input must originate from
        // a trusted internal provider adapter.

        if (errorCode == "UNREGISTERED" ||
            (errorCode == "INVALID_ARGUMENT" &&
                confirmedInvalidToken))
        {
            return new NotificationRetryDecisionDto
            {
                FinalStatus =
                    NotificationDeliveryStatus.Failed,

                ErrorCode = "INVALID_TOKEN",

                DeactivateRegistration = true
            };
        }

        bool quotaError = errorCode is
            "QUOTA_EXCEEDED" or "429";

        bool transientError = errorCode is
            "TIMEOUT" or
            "500" or
            "503" or
            "INTERNAL" or
            "UNAVAILABLE";

        if (!quotaError && !transientError)
        {
            return new NotificationRetryDecisionDto
            {
                FinalStatus =
                    NotificationDeliveryStatus.Failed,

                ErrorCode = errorCode switch
                {
                    "INVALID_ARGUMENT" =>
                        "INVALID_PAYLOAD",

                    "SENDER_ID_MISMATCH" =>
                        "SENDER_ID_MISMATCH",

                    "UNAUTHENTICATED" =>
                        "PROVIDER_AUTH_FAILURE",

                    "PERMISSION_DENIED" =>
                        "PROVIDER_AUTH_FAILURE",

                    _ => "PROVIDER_FAILURE"
                },

                RequiresOperatorReview = true
            };
        }

        if (utcNow >= expiresAt)
        {
            return Final(
                NotificationDeliveryStatus.Expired,
                "PUSH_EXPIRED");
        }

        if (attemptNo >= MaximumAttempts)
        {
            return Final(
                NotificationDeliveryStatus.Failed,
                "RETRY_EXHAUSTED");
        }

        int baseSeconds = quotaError
            ? 60 * (1 << (attemptNo - 1))
            : 30 * (1 << (attemptNo - 1));

        double delaySeconds =
            baseSeconds * (1 + jitterFraction);

        DateTime nextAttemptAt =
            utcNow.AddSeconds(delaySeconds);

        if (retryAfter.HasValue &&
            retryAfter.Value > nextAttemptAt)
        {
            nextAttemptAt = retryAfter.Value;
        }

        if (nextAttemptAt >= expiresAt)
        {
            return Final(
                NotificationDeliveryStatus.Expired,
                "RETRY_AFTER_EXPIRY");
        }

        return new NotificationRetryDecisionDto
        {
            FinalStatus =
                NotificationDeliveryStatus.FailedTransient,

            ErrorCode = quotaError
                ? "QUOTA_EXCEEDED"
                : errorCode,

            NextAttemptAt = nextAttemptAt
        };
    }

    private static NotificationRetryDecisionDto Final(
        string status,
        string errorCode)
    {
        return new NotificationRetryDecisionDto
        {
            FinalStatus = status,
            ErrorCode = errorCode
        };
    }
}