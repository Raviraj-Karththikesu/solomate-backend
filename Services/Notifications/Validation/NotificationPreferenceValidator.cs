using System.ComponentModel.DataAnnotations;
using Solo_Mate_backend.DTOs.Notifications;

namespace Solo_Mate_backend.Services.Notifications.Validation;

public static class NotificationPreferenceValidator
{
    public static void ValidateUpdate(
        Guid userId,
        Guid sessionId,
        UpdateNotificationPreferenceRequest request)
    {
        NotificationValidator.ValidateAccount(
            userId, sessionId);

        ArgumentNullException.ThrowIfNull(request);

        if (request.Version < 0)
        {
            throw new ValidationException(
                "Preference Version cannot be negative.");
        }

        // Actual optimistic concurrency is enforced
        // by the approved persistence implementation.
    }
}