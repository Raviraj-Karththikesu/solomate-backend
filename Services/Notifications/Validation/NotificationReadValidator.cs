using System.ComponentModel.DataAnnotations;
using Solo_Mate_backend.DTOs.Notifications;

namespace Solo_Mate_backend.Services.Notifications.Validation;

public static class NotificationReadValidator
{
    public static void ValidateMarkRead(
        Guid userId,
        Guid sessionId,
        Guid notificationId)
    {
        NotificationValidator.ValidateAccount(
            userId, sessionId);

        NotificationValidator.ValidateId(
            notificationId, nameof(notificationId));
    }

    public static void ValidateReadAll(
        Guid userId,
        Guid sessionId,
        ReadAllRequest request)
    {
        NotificationValidator.ValidateAccount(
            userId, sessionId);

        ArgumentNullException.ThrowIfNull(request);

        NotificationValidator.ValidateOpaqueValue(
            request.ReadAllBoundary,
            "ReadAllBoundary");
    }

    /// <summary>
    /// Validate claims after cryptographic verification.
    /// This method does not verify a token signature.
    /// </summary>
    public static void ValidateVerifiedBoundary(
        Guid userId,
        NotificationReadBoundaryDto boundary,
        DateTime utcNow)
    {
        ArgumentNullException.ThrowIfNull(boundary);

        NotificationValidator.ValidateId(
            userId, nameof(userId));

        NotificationValidator.ValidateId(
            boundary.UserId, "BoundaryUserId");

        if (boundary.UserId != userId)
        {
            throw new UnauthorizedAccessException(
                "Read boundary account mismatch.");
        }

        NotificationValidator.ValidateId(
            boundary.BoundaryNotificationId,
            "BoundaryNotificationId");

        NotificationValidator.ValidateUtc(
            utcNow, nameof(utcNow));

        NotificationValidator.ValidateUtc(
            boundary.BoundaryCreatedAt,
            "BoundaryCreatedAt");

        NotificationValidator.ValidateUtc(
            boundary.IssuedAt, "IssuedAt");

        NotificationValidator.ValidateUtc(
            boundary.ExpiresAt, "ExpiresAt");

        if (boundary.BoundaryCreatedAt > boundary.IssuedAt ||
            boundary.IssuedAt > utcNow ||
            boundary.ExpiresAt <= boundary.IssuedAt)
        {
            throw new ValidationException(
                "Invalid read boundary timestamps.");
        }

        if (boundary.ExpiresAt <= utcNow)
        {
            throw new ValidationException(
                "Read boundary has expired.");
        }

        // Seven-day lifetime is the proposed Task 07 rule.
        if (boundary.ExpiresAt - boundary.IssuedAt >
            TimeSpan.FromDays(7))
        {
            throw new ValidationException(
                "Read boundary lifetime is invalid.");
        }
    }
}