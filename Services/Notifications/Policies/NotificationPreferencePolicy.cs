using Solo_Mate_backend.DTOs.Notifications;
using Solo_Mate_backend.Interfaces.Repositories.Notifications;
using Solo_Mate_backend.Services.Notifications.Validation;

namespace Solo_Mate_backend.Services.Notifications.Policies;

public sealed class NotificationPreferencePolicy
{
    private readonly INotificationPreferenceRepository
        _repository;

    private readonly NotificationAccountPolicy
        _accountPolicy;

    public NotificationPreferencePolicy(
        INotificationPreferenceRepository repository,
        NotificationAccountPolicy accountPolicy)
    {
        _repository = repository
            ?? throw new ArgumentNullException(nameof(repository));

        _accountPolicy = accountPolicy
            ?? throw new ArgumentNullException(nameof(accountPolicy));
    }

    public async Task<bool> IsPushAllowedAsync(
        Guid userId,
        Guid sessionId,
        string eventType,
        CancellationToken cancellationToken = default)
    {
        await _accountPolicy.ValidateAccessAsync(
            userId,
            sessionId,
            cancellationToken);

        var preferences =
            await _repository.GetAsync(
                userId,
                cancellationToken);

        // Missing persisted configuration must not
        // accidentally authorize a push dispatch.
        if (preferences is null)
        {
            return false;
        }

        return IsPushEnabled(
            preferences, eventType);
    }

    public static bool IsPushEnabled(
        NotificationPreferenceDto preferences,
        string eventType)
    {
        ArgumentNullException.ThrowIfNull(preferences);

        if (!preferences.PushEnabled)
        {
            return false;
        }

        return eventType switch
        {
            NotificationEventTypes.ConnectionRequested or
            NotificationEventTypes.ConnectionAccepted =>
                preferences.ConnectMePush,

            NotificationEventTypes.ChatMessageCreated =>
                preferences.ChatPush,

            NotificationEventTypes.HelpOfferCreated or
            NotificationEventTypes.HelpAssignmentCreated or
            NotificationEventTypes.HelpRequestCompleted or
            NotificationEventTypes.HelpRequestCancelled =>
                preferences.HelpMePush,

            _ => false
        };
    }

    public async Task<bool> IsCurrentVersionAsync(
        Guid userId,
        Guid sessionId,
        UpdateNotificationPreferenceRequest request,
        CancellationToken cancellationToken = default)
    {
        NotificationPreferenceValidator.ValidateUpdate(
            userId,
            sessionId,
            request);

        await _accountPolicy.ValidateAccessAsync(
            userId,
            sessionId,
            cancellationToken);

        var preferences =
            await _repository.GetAsync(
                userId,
                cancellationToken);

        return preferences is not null &&
            preferences.Version == request.Version;

        // This check is advisory.
        // The final update must use atomic
        // optimistic concurrency enforcement.
    }
}