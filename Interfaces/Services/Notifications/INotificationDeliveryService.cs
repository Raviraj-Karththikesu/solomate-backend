namespace Solo_Mate_backend.Interfaces.Services.Notifications;

/// <summary>
/// Internal delivery orchestration.
/// Provider and worker activation require approval.
/// </summary>
public interface INotificationDeliveryService
{
    Task<int> ProcessDueAttemptsAsync(
        int limit,
        CancellationToken cancellationToken = default);

    Task<int> RecoverExpiredLeasesAsync(
        CancellationToken cancellationToken = default);
}