using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Solo_Mate_backend.DTOs.Notifications;
using Solo_Mate_backend.Interfaces.Repositories.HelpMe;
using Solo_Mate_backend.Interfaces.Services.HelpMe;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Services.HelpMe.Notifications;
using Solo_Mate_backend.Services.Notifications.Policies;
using Solo_Mate_backend.Services.Notifications.Serialization;
using Solo_Mate_backend.Services.Notifications.Validation;

namespace Solo_Mate_backend.Services.HelpMe.Application;

/// <summary>
/// Stages HelpMe notification events into the shared transactional outbox,
/// inside the caller's HelpMe transaction. Never delivers, never commits.
/// Queued is not delivered: delivery is owned by the Notifications worker.
/// </summary>
public sealed class HelpMeNotificationOutbox(IHelpMeLifecycleRepository lifecycle, HelpMeModuleOptions options)
    : IHelpNotificationOutbox
{
    public async Task EnqueueAsync(HelpNotificationEvent notificationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(notificationEvent);
        cancellationToken.ThrowIfCancellationRequested();
        if (!HelpNotificationEventValidator.IsValid(notificationEvent))
            throw new InvalidOperationException("Invalid HelpMe notification event.");

        // Contract bridge (recorded for lead review): HelpMe defines OfferCreated as a
        // system event with no actor, while the shared Notifications validator requires an
        // actor for every non-system event. The outbox row is attributed to the requester
        // whose request produced the offer; the HelpMe event itself is not altered.
        var actorUserId = notificationEvent.ActorUserId;
        if (actorUserId is null && notificationEvent.EventType == HelpNotificationEventType.OfferCreated)
            actorUserId = (await lifecycle.FindRequestAsync(notificationEvent.RequestId, cancellationToken))?.RequesterUserId
                ?? throw new InvalidOperationException("Offer notification requires a persisted request.");

        var occurred = notificationEvent.OccurredAt.ToUniversalTime();
        var lifetime = notificationEvent.EventType switch
        {
            HelpNotificationEventType.OfferCreated =>
                options.Matching.OfferValidity < TimeSpan.FromMinutes(15) ? options.Matching.OfferValidity : TimeSpan.FromMinutes(15),
            HelpNotificationEventType.AssignmentCreated or HelpNotificationEventType.RequestCancelled => TimeSpan.FromHours(1),
            HelpNotificationEventType.RequestCompleted => TimeSpan.FromHours(24),
            HelpNotificationEventType.RequestAvailable => options.Matching.OverallMatchingDeadline,
            _ => throw new InvalidOperationException("Unsupported HelpMe notification event.")
        };

        // Stable event id from the domain deduplication key: a duplicate fails the whole transaction.
        var eventId = new Guid(SHA256.HashData(Encoding.UTF8.GetBytes(
            "SoloMate.HelpMe.Outbox.v1|" + notificationEvent.DeduplicationKey)).AsSpan(0, 16));

        var item = new NotificationEventDto
        {
            EventId = eventId, SchemaVersion = 1, EventType = notificationEvent.EventType,
            AggregateType = "HelpRequest", AggregateId = notificationEvent.RequestId,
            ActorUserId = actorUserId,
            RecipientUserIds = notificationEvent.RecipientUserId is Guid recipient ? new[] { recipient } : Array.Empty<Guid>(),
            OccurredAt = occurred.UtcDateTime, ExpiresAt = occurred.Add(lifetime).UtcDateTime,
            Data = new NotificationEventDataDto
            {
                HelpRequestId = notificationEvent.RequestId, HelpOfferId = notificationEvent.OfferId,
                AssignmentId = notificationEvent.AssignmentId
            }
        };
        NotificationEventValidator.ValidateEvent(item);
        NotificationEventPolicy.ValidateMaximumPushLifetime(item);

        lifecycle.StageOutboxEvent(new OutboxEvent
        {
            EventId = item.EventId, SchemaVersion = 1, EventType = item.EventType, AggregateType = item.AggregateType,
            AggregateId = item.AggregateId, ActorUserId = item.ActorUserId,
            RecipientUserIdsJson = JsonSerializer.Serialize(item.RecipientUserIds),
            DataJson = NotificationEventJsonCodec.SerializeData(item),
            OccurredAt = occurred, ExpiresAt = new DateTimeOffset(item.ExpiresAt),
            ProcessingStatus = "Pending", RetryCount = 0, NextAttemptAt = occurred, CreatedAt = occurred, UpdatedAt = occurred
        });
    }
}

/// <summary>Used when the Notifications producer is not enabled (mirrors the Connect Me producer gate).</summary>
public sealed class DisabledHelpNotificationOutbox : IHelpNotificationOutbox
{
    public Task EnqueueAsync(HelpNotificationEvent notificationEvent, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(notificationEvent);
        return Task.CompletedTask;
    }
}
