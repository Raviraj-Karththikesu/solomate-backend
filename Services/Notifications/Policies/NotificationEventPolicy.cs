using System.ComponentModel.DataAnnotations;
using Solo_Mate_backend.DTOs.Notifications;
using Solo_Mate_backend.Interfaces.Repositories.Notifications;
using Solo_Mate_backend.Services.Notifications.Validation;

namespace Solo_Mate_backend.Services.Notifications.Policies;

public sealed class NotificationEventPolicy
{
    private readonly INotificationAccountRepository
        _accountRepository;

    private readonly INotificationTargetRepository
        _targetRepository;

    public NotificationEventPolicy(
        INotificationAccountRepository accountRepository,
        INotificationTargetRepository targetRepository)
    {
        _accountRepository = accountRepository
            ?? throw new ArgumentNullException(
                nameof(accountRepository));

        _targetRepository = targetRepository
            ?? throw new ArgumentNullException(
                nameof(targetRepository));
    }

    public async Task<IReadOnlyList<Guid>>
        GetEligibleRecipientsAsync(
            NotificationEventDto notificationEvent,
            CancellationToken cancellationToken = default)
    {
        NotificationEventValidator.ValidateEvent(
            notificationEvent);

        ValidateMaximumPushLifetime(
            notificationEvent);

        if (!await _targetRepository
            .ValidateEventRelationshipsAsync(
                notificationEvent,
                cancellationToken))
        {
            throw new ValidationException(
                "Invalid trusted event relationships.");
        }

        if (notificationEvent.EventType ==
            NotificationEventTypes.HelpRequestAvailable)
        {
            return Array.Empty<Guid>();
        }

        var eligibleRecipients = new List<Guid>();

        foreach (Guid recipientId in
            notificationEvent.RecipientUserIds)
        {
            cancellationToken.ThrowIfCancellationRequested();

            bool active =
                await _accountRepository.IsActiveTravelerAsync(
                    recipientId,
                    cancellationToken);

            if (!active)
            {
                continue;
            }

            bool eligible =
                await _targetRepository.IsEligibleRecipientAsync(
                    notificationEvent,
                    recipientId,
                    cancellationToken);

            if (eligible)
            {
                eligibleRecipients.Add(recipientId);
            }
        }

        return eligibleRecipients.AsReadOnly();

        // Final inbox uniqueness, recipient eligibility
        // and lease ownership must be rechecked
        // inside the atomic persistence operation.
    }

    public static void ValidateMaximumPushLifetime(
        NotificationEventDto notificationEvent)
    {
        ArgumentNullException.ThrowIfNull(notificationEvent);

        TimeSpan? maximumLifetime =
            notificationEvent.EventType switch
        {
            NotificationEventTypes.ConnectionRequested or
            NotificationEventTypes.ConnectionAccepted or
            NotificationEventTypes.ChatMessageCreated or
            NotificationEventTypes.HelpRequestCompleted =>
                TimeSpan.FromHours(24),

            NotificationEventTypes.HelpOfferCreated =>
                TimeSpan.FromMinutes(15),

            NotificationEventTypes.HelpAssignmentCreated or
            NotificationEventTypes.HelpRequestCancelled =>
                TimeSpan.FromHours(1),

            NotificationEventTypes.HelpRequestAvailable =>
                null,

            _ => throw new ValidationException(
                "Unsupported notification event type.")
        };

        if (maximumLifetime.HasValue &&
            notificationEvent.ExpiresAt -
                notificationEvent.OccurredAt >
                maximumLifetime.Value)
        {
            throw new ValidationException(
                "Event exceeds the allowed push lifetime.");
        }

        // HelpOffer expiry must also be restricted
        // to the actual approved offer deadline.
        // Domain relationship validation owns that check.
    }

    public static bool IsPushExpired(
        NotificationEventDto notificationEvent,
        DateTime utcNow)
    {
        ArgumentNullException.ThrowIfNull(notificationEvent);

        NotificationValidator.ValidateUtc(
            utcNow, nameof(utcNow));

        NotificationValidator.ValidateUtc(
            notificationEvent.ExpiresAt,
            "ExpiresAt");

        return utcNow >= notificationEvent.ExpiresAt;
    }
}