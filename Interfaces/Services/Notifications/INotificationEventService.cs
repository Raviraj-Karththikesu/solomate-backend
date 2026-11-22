namespace Solo_Mate_backend.Interfaces.Services.Notifications;

/// <summary>
/// Trusted internal worker contract.
/// Public clients cannot publish arbitrary events.
/// </summary>
public interface INotificationEventService
{
    Task<int> ProcessDueEventsAsync(
        int limit,
        CancellationToken cancellationToken = default);
}