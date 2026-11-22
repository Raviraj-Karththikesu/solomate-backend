using Solo_Mate_backend.DTOs.Notifications;

namespace Solo_Mate_backend.Interfaces.Services.Notifications;

public interface INotificationBoundaryService
{
    string CreateReadAllBoundary(
        NotificationReadBoundaryDto boundary);

    /// <summary>
    /// Validate signature, purpose, account and expiry.
    /// An expired boundary must not authorize a write.
    /// </summary>
    NotificationReadBoundaryDto ValidateReadAllBoundary(
        Guid userId,
        string token,
        DateTime utcNow);

    string CreatePagingCursor(
        Guid userId,
        string filter,
        DateTime createdAt,
        Guid notificationId,
        DateTime utcNow);

    /// <summary>
    /// Paging cursors cannot be reused as
    /// read-all authorization tokens.
    /// </summary>
    (DateTime CreatedAt, Guid NotificationId)
        ValidatePagingCursor(
            Guid userId,
            string filter,
            string cursor,
            DateTime utcNow);
}