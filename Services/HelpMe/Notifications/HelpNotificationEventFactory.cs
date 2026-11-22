namespace Solo_Mate_backend.Services.HelpMe.Notifications;

/// <summary>
/// Creates logical events for transactional persistence.
/// Does not dispatch notifications.
/// </summary>
public static class HelpNotificationEventFactory
{
    public static HelpNotificationEvent RequestAvailable(
        Guid requestId,
        Guid requesterUserId,
        DateTimeOffset occurredAt)
    {
        return Create(
            HelpNotificationEventType.RequestAvailable,
            requestId,
            offerId: null,
            assignmentId: null,
            actorUserId: requesterUserId,
            recipientUserId: null,
            occurredAt: occurredAt);
    }

    public static HelpNotificationEvent OfferCreated(
        Guid requestId,
        Guid offerId,
        Guid helperUserId,
        DateTimeOffset occurredAt)
    {
        return Create(
            HelpNotificationEventType.OfferCreated,
            requestId,
            offerId,
            assignmentId: null,
            actorUserId: null,
            recipientUserId: helperUserId,
            occurredAt: occurredAt);
    }

    public static HelpNotificationEvent AssignmentCreated(
        Guid requestId,
        Guid assignmentId,
        Guid helperUserId,
        Guid requesterUserId,
        DateTimeOffset occurredAt)
    {
        return Create(
            HelpNotificationEventType.AssignmentCreated,
            requestId,
            offerId: null,
            assignmentId: assignmentId,
            actorUserId: helperUserId,
            recipientUserId: requesterUserId,
            occurredAt: occurredAt);
    }

    public static HelpNotificationEvent RequestCompleted(
        Guid requestId,
        Guid assignmentId,
        Guid requesterUserId,
        Guid helperUserId,
        DateTimeOffset occurredAt)
    {
        return Create(
            HelpNotificationEventType.RequestCompleted,
            requestId,
            offerId: null,
            assignmentId: assignmentId,
            actorUserId: requesterUserId,
            recipientUserId: helperUserId,
            occurredAt: occurredAt);
    }

    public static HelpNotificationEvent RequestCancelled(
        Guid requestId,
        Guid? assignmentId,
        Guid? actorUserId,
        Guid affectedUserId,
        DateTimeOffset occurredAt)
    {
        return Create(
            HelpNotificationEventType.RequestCancelled,
            requestId,
            offerId: null,
            assignmentId: assignmentId,
            actorUserId: actorUserId,
            recipientUserId: affectedUserId,
            occurredAt: occurredAt);
    }

    private static HelpNotificationEvent Create(
        string eventType,
        Guid requestId,
        Guid? offerId,
        Guid? assignmentId,
        Guid? actorUserId,
        Guid? recipientUserId,
        DateTimeOffset occurredAt)
    {
        var key = BuildDeduplicationKey(
            eventType,
            requestId,
            offerId,
            assignmentId,
            recipientUserId);

        var notificationEvent = new HelpNotificationEvent
        {
            EventId = Guid.NewGuid(),

            EventType = eventType,

            RequestId = requestId,

            OfferId = offerId,

            AssignmentId = assignmentId,

            ActorUserId = actorUserId,

            RecipientUserId = recipientUserId,

            OccurredAt = occurredAt.ToUniversalTime(),

            DeduplicationKey = key
        };

        if (!HelpNotificationEventValidator.IsValid(
                notificationEvent))
        {
            throw new ArgumentException(
                "Invalid HelpMe notification event.");
        }

        return notificationEvent;
    }

    internal static string BuildDeduplicationKey(
        string eventType,
        Guid requestId,
        Guid? offerId,
        Guid? assignmentId,
        Guid? recipientUserId)
    {
        return string.Join(
            ":",
            "helpme",
            eventType,
            requestId.ToString("N"),
            offerId?.ToString("N") ?? "none",
            assignmentId?.ToString("N") ?? "none",
            recipientUserId?.ToString("N") ?? "internal");
    }
}
