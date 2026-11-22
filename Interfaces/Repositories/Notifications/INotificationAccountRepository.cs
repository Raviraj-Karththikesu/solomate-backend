namespace Solo_Mate_backend.Interfaces.Repositories.Notifications;

public interface INotificationAccountRepository
{
    Task<bool> IsActiveTravelerAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<bool> IsActiveSessionAsync(
        Guid userId,
        Guid sessionId,
        CancellationToken cancellationToken = default);
}