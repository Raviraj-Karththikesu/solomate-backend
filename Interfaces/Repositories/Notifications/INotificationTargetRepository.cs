using Solo_Mate_backend.DTOs.Notifications;

namespace Solo_Mate_backend.Interfaces.Repositories.Notifications;

public interface INotificationTargetRepository
{
    /// <summary>
    /// Validate the trusted producer record and
    /// event-specific identifier relationships.
    /// UUID syntax alone is insufficient.
    /// </summary>
    Task<bool> ValidateEventRelationshipsAsync(
        NotificationEventDto notificationEvent,
        CancellationToken cancellationToken = default);

    Task<bool> IsEligibleRecipientAsync(
        NotificationEventDto notificationEvent,
        Guid recipientUserId,
        CancellationToken cancellationToken = default);

    Task<bool> CanAccessTargetAsync(
        Guid userId,
        string targetType,
        Guid targetId,
        CancellationToken cancellationToken = default);

    Task<bool> IsPushTargetCurrentAsync(
        Guid userId,
        string eventType,
        string targetType,
        Guid targetId,
        CancellationToken cancellationToken = default);
}