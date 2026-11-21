using System.ComponentModel.DataAnnotations;
using Solo_Mate_backend.DTOs.Notifications;

namespace Solo_Mate_backend.Services.Notifications.Validation;

public static class NotificationQueryValidator
{
    public static void ValidateQuery(
        Guid userId,
        Guid sessionId,
        NotificationQuery query)
    {
        NotificationValidator.ValidateAccount(
            userId, sessionId);

        ArgumentNullException.ThrowIfNull(query);

        if (query.Filter != "all" &&
            query.Filter != "unread")
        {
            throw new ValidationException(
                "Filter must be all or unread.");
        }

        if (query.Limit < 1 || query.Limit > 50)
        {
            throw new ValidationException(
                "Limit must be between 1 and 50.");
        }

        if (query.Cursor is not null)
        {
            NotificationValidator.ValidateOpaqueValue(
                query.Cursor, "Cursor");
        }

        // Cursor signature, purpose, account binding
        // and expiry require boundary-service validation.
    }
}