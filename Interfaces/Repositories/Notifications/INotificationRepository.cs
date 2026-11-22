using Solo_Mate_backend.DTOs.Notifications;

namespace Solo_Mate_backend.Interfaces.Repositories.Notifications;

public interface INotificationRepository
{
    /// <summary>
    /// Apply account ownership, validated paging and
    /// documented deterministic UUID ordering.
    /// Capture the read-all boundary consistently
    /// with serialized inbox insertion.
    /// </summary>
    Task<NotificationPage> GetPageAsync(
        Guid userId,
        NotificationQuery query,
        CancellationToken cancellationToken = default);

    Task<NotificationTargetDto?> GetOwnedTargetAsync(
        Guid userId,
        Guid notificationId,
        CancellationToken cancellationToken = default);

    Task<bool> ExistsForRecipientAsync(
        Guid eventId,
        Guid recipientUserId,
        CancellationToken cancellationToken = default);

    Task<int> GetUnreadCountAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Set ReadAt once using server UTC.
    /// Return false for missing or not-owned records.
    /// Target availability does not prevent marking read.
    /// </summary>
    Task<bool> MarkReadAsync(
        Guid userId,
        Guid notificationId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Update only owned notifications through
    /// the validated snapshot boundary.
    /// </summary>
    Task MarkAllReadAsync(
        Guid userId,
        NotificationReadBoundaryDto boundary,
        CancellationToken cancellationToken = default);
}