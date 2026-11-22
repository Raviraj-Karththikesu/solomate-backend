using Solo_Mate_backend.DTOs.Notifications;

namespace Solo_Mate_backend.Interfaces.Services.Notifications;

public interface INotificationService
{
    Task<NotificationPage> GetNotificationsAsync(
        Guid userId,
        Guid sessionId,
        NotificationQuery query,
        CancellationToken cancellationToken = default);

    Task MarkReadAsync(
        Guid userId,
        Guid sessionId,
        Guid notificationId,
        CancellationToken cancellationToken = default);

    Task MarkAllReadAsync(
        Guid userId,
        Guid sessionId,
        ReadAllRequest request,
        CancellationToken cancellationToken = default);

    Task<TargetResolutionDto> ResolveTargetAsync(
        Guid userId,
        Guid sessionId,
        Guid notificationId,
        CancellationToken cancellationToken = default);
}