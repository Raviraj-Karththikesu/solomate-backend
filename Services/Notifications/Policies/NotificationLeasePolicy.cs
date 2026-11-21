using System.ComponentModel.DataAnnotations;
using Solo_Mate_backend.DTOs.Notifications;
using Solo_Mate_backend.Services.Notifications.Validation;

namespace Solo_Mate_backend.Services.Notifications.Policies;

public static class NotificationLeasePolicy
{
    public const int LeaseSeconds = 120;

    public const int RecoveryIntervalSeconds = 60;

    public static DateTime CalculateLeaseUntil(
        DateTime utcNow)
    {
        NotificationValidator.ValidateUtc(
            utcNow, nameof(utcNow));

        return utcNow.AddSeconds(LeaseSeconds);
    }

    public static bool HasLiveClaim(
        NotificationDeliveryDto attempt,
        Guid leaseOwner,
        DateTime utcNow)
    {
        ArgumentNullException.ThrowIfNull(attempt);

        NotificationValidator.ValidateId(
            leaseOwner, nameof(leaseOwner));

        NotificationValidator.ValidateUtc(
            utcNow, nameof(utcNow));

        return attempt.Status ==
                NotificationDeliveryStatus.Sending &&
            !attempt.CompletedAt.HasValue &&
            attempt.LeaseOwner == leaseOwner &&
            attempt.LeaseUntil.HasValue &&
            attempt.LeaseUntil.Value.Kind ==
                DateTimeKind.Utc &&
            attempt.LeaseUntil.Value > utcNow;
    }

    public static bool RequiresRecovery(
        NotificationDeliveryDto attempt,
        DateTime utcNow)
    {
        ArgumentNullException.ThrowIfNull(attempt);

        NotificationValidator.ValidateUtc(
            utcNow, nameof(utcNow));

        return attempt.Status ==
                NotificationDeliveryStatus.Sending &&
            !attempt.CompletedAt.HasValue &&
            attempt.LeaseOwner.HasValue &&
            attempt.LeaseOwner.Value != Guid.Empty &&
            attempt.LeaseUntil.HasValue &&
            attempt.LeaseUntil.Value.Kind ==
                DateTimeKind.Utc &&
            attempt.LeaseUntil.Value <= utcNow;
    }

    public static NotificationRetryDecisionDto
        DecideRecovery(
            NotificationDeliveryDto attempt,
            bool stillEligible,
            DateTime utcNow,
            DateTime expiresAt,
            double jitterFraction = 0)
    {
        if (!RequiresRecovery(attempt, utcNow))
        {
            throw new InvalidOperationException(
                "Attempt does not have an expired Sending lease.");
        }

        NotificationValidator.ValidateUtc(
            expiresAt, nameof(expiresAt));

        if (attempt.AttemptNo < 1 ||
            attempt.AttemptNo >
                NotificationRetryPolicy.MaximumAttempts)
        {
            throw new ValidationException(
                "Invalid recovery attempt number.");
        }

        if (!stillEligible)
        {
            return Unknown("RECOVERY_SUPPRESSED");
        }

        if (utcNow >= expiresAt)
        {
            return Unknown("RECOVERY_EXPIRED");
        }

        if (attempt.AttemptNo >=
            NotificationRetryPolicy.MaximumAttempts)
        {
            return Unknown("RETRY_EXHAUSTED");
        }

        var retry = NotificationRetryPolicy.Decide(
            attempt.AttemptNo,
            "TIMEOUT",
            utcNow,
            expiresAt,
            jitterFraction);

        return new NotificationRetryDecisionDto
        {
            FinalStatus =
                NotificationDeliveryStatus.UnknownOutcome,

            ErrorCode = retry.ShouldRetry
                ? "LEASE_EXPIRED"
                : retry.ErrorCode,

            NextAttemptAt = retry.NextAttemptAt
        };
    }

    private static NotificationRetryDecisionDto Unknown(
        string errorCode)
    {
        return new NotificationRetryDecisionDto
        {
            FinalStatus =
                NotificationDeliveryStatus.UnknownOutcome,

            ErrorCode = errorCode
        };
    }
}