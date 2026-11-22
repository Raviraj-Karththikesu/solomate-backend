using Solo_Mate_backend.DTOs.Notifications;
using Solo_Mate_backend.Exceptions;
using Solo_Mate_backend.Interfaces.Repositories.Notifications;
using Solo_Mate_backend.Services.Notifications.Validation;

namespace Solo_Mate_backend.Services.Notifications.Policies;

public sealed class NotificationAccessPolicy
{
    private readonly INotificationRepository _repository;

    private readonly INotificationTargetRepository
        _targetRepository;

    private readonly NotificationAccountPolicy
        _accountPolicy;

    public NotificationAccessPolicy(
        INotificationRepository repository,
        INotificationTargetRepository targetRepository,
        NotificationAccountPolicy accountPolicy)
    {
        _repository = repository
            ?? throw new ArgumentNullException(nameof(repository));

        _targetRepository = targetRepository
            ?? throw new ArgumentNullException(
                nameof(targetRepository));

        _accountPolicy = accountPolicy
            ?? throw new ArgumentNullException(
                nameof(accountPolicy));
    }

    public async Task<NotificationTargetDto> GetOwnedTargetAsync(
        Guid userId,
        Guid sessionId,
        Guid notificationId,
        CancellationToken cancellationToken = default)
    {
        NotificationReadValidator.ValidateMarkRead(
            userId, sessionId, notificationId);

        await _accountPolicy.ValidateAccessAsync(
            userId,
            sessionId,
            cancellationToken);

        var target =
            await _repository.GetOwnedTargetAsync(
                userId,
                notificationId,
                cancellationToken);

        if (target is null ||
            target.RecipientUserId != userId ||
            target.NotificationId != notificationId)
        {
            throw new NotFoundException(
                "Notification not found.");
        }

        return target;
    }

    public async Task<TargetResolutionDto> ResolveTargetAsync(
        Guid userId,
        Guid sessionId,
        Guid notificationId,
        CancellationToken cancellationToken = default)
    {
        var target = await GetOwnedTargetAsync(
            userId,
            sessionId,
            notificationId,
            cancellationToken);

        string? expectedType = target.EventType switch
        {
            NotificationEventTypes.ConnectionRequested =>
                "ConnectionRequest",

            NotificationEventTypes.ConnectionAccepted =>
                "Connection",

            NotificationEventTypes.ChatMessageCreated =>
                "Conversation",

            NotificationEventTypes.HelpOfferCreated =>
                "HelpOffer",

            NotificationEventTypes.HelpAssignmentCreated =>
                "HelpRequest",

            NotificationEventTypes.HelpRequestCompleted =>
                "HelpRequest",

            NotificationEventTypes.HelpRequestCancelled =>
                "HelpRequest",

            _ => null
        };

        if (expectedType is null ||
            target.TargetType != expectedType ||
            target.TargetId == Guid.Empty)
        {
            return new TargetResolutionDto
            {
                Available = false
            };
        }

        bool authorized =
            await _targetRepository.CanAccessTargetAsync(
                userId,
                target.TargetType,
                target.TargetId,
                cancellationToken);

        if (!authorized)
        {
            return new TargetResolutionDto
            {
                Available = false
            };
        }

        // Push expiry is not automatically the same
        // as domain target expiry. The target repository
        // must enforce current domain eligibility.

        return new TargetResolutionDto
        {
            Available = true,
            TargetType = target.TargetType,
            TargetId = target.TargetId
        };
    }
}