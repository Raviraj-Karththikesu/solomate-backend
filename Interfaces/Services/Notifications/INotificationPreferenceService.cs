using Solo_Mate_backend.DTOs.Notifications;

namespace Solo_Mate_backend.Interfaces.Services.Notifications;

public interface INotificationPreferenceService
{
    Task<NotificationPreferenceDto> GetPreferencesAsync(
        Guid userId,
        Guid sessionId,
        CancellationToken cancellationToken = default);

    Task<NotificationPreferenceDto> UpdatePreferencesAsync(
        Guid userId,
        Guid sessionId,
        UpdateNotificationPreferenceRequest request,
        CancellationToken cancellationToken = default);
}