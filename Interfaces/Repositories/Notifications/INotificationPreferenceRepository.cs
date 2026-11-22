using Solo_Mate_backend.DTOs.Notifications;

namespace Solo_Mate_backend.Interfaces.Repositories.Notifications;

public interface INotificationPreferenceRepository
{
    Task<NotificationPreferenceDto?> GetAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Save atomically only when request.Version
    /// matches the persisted preference version.
    /// Increment Version on successful update.
    /// Return null for a concurrency conflict.
    /// </summary>
    Task<NotificationPreferenceDto?> TryUpdateAsync(
        Guid userId,
        UpdateNotificationPreferenceRequest request,
        CancellationToken cancellationToken = default);
}