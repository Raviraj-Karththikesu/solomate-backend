using System.ComponentModel.DataAnnotations;
using Solo_Mate_backend.Services.Notifications.Validation;

namespace Solo_Mate_backend.Services.Notifications.Policies;

public static class NotificationOutboxPolicy
{
    public const int MaximumProcessingRetries = 3;

    /// <summary>
    /// retryCount is the number of retries already
    /// scheduled for this outbox event.
    /// Zero means the initial processing attempt.
    /// Null means quarantine; no more automatic retries.
    /// </summary>
    public static DateTime? GetNextProcessingRetry(
        int retryCount,
        DateTime utcNow)
    {
        NotificationValidator.ValidateUtc(
            utcNow, nameof(utcNow));

        if (retryCount < 0)
        {
            throw new ValidationException(
                "RetryCount cannot be negative.");
        }

        if (retryCount >= MaximumProcessingRetries)
        {
            return null;
        }

        int delaySeconds =
            30 * (1 << retryCount);

        return utcNow.AddSeconds(delaySeconds);
    }

    public static bool HasLiveClaim(
        string processingStatus,
        Guid? currentLeaseOwner,
        DateTime? leaseUntil,
        Guid expectedLeaseOwner,
        DateTime utcNow)
    {
        NotificationValidator.ValidateId(
            expectedLeaseOwner,
            nameof(expectedLeaseOwner));

        NotificationValidator.ValidateUtc(
            utcNow, nameof(utcNow));

        return processingStatus == "Processing" &&
            currentLeaseOwner == expectedLeaseOwner &&
            leaseUntil.HasValue &&
            leaseUntil.Value.Kind == DateTimeKind.Utc &&
            leaseUntil.Value > utcNow;
    }

    public static bool RequiresQuarantine(
        bool validSchema,
        bool validEventRelationships,
        int retryCount)
    {
        if (retryCount < 0)
        {
            throw new ValidationException(
                "RetryCount cannot be negative.");
        }

        return !validSchema ||
            !validEventRelationships ||
            retryCount >= MaximumProcessingRetries;
    }
}