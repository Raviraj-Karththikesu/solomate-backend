using Solo_Mate_backend.Interfaces.Repositories.Notifications;
using Solo_Mate_backend.Services.Notifications.Validation;

namespace Solo_Mate_backend.Services.Notifications.Policies;

public sealed class NotificationAccountPolicy
{
    private readonly INotificationAccountRepository _repository;

    public NotificationAccountPolicy(
        INotificationAccountRepository repository)
    {
        _repository = repository
            ?? throw new ArgumentNullException(nameof(repository));
    }

    public async Task ValidateAccessAsync(
        Guid userId,
        Guid sessionId,
        CancellationToken cancellationToken = default)
    {
        NotificationValidator.ValidateAccount(
            userId, sessionId);

        if (!await _repository.IsActiveTravelerAsync(
            userId, cancellationToken))
        {
            throw new UnauthorizedAccessException(
                "An active traveler account is required.");
        }

        if (!await _repository.IsActiveSessionAsync(
            userId, sessionId, cancellationToken))
        {
            throw new UnauthorizedAccessException(
                "An active account session is required.");
        }
    }
}