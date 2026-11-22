namespace Solo_Mate_backend.Services.HelpMe.Notifications;

public static class HelpNotificationEventValidator
{
    public static bool IsValid(
        HelpNotificationEvent? notificationEvent)
    {
        if (notificationEvent is null)
        {
            return false;
        }

        if (notificationEvent.EventId == Guid.Empty ||
            notificationEvent.RequestId == Guid.Empty ||
            !HelpNotificationEventType.IsSupported(
                notificationEvent.EventType))
        {
            return false;
        }

        if (notificationEvent.ActorUserId == Guid.Empty ||
            notificationEvent.RecipientUserId == Guid.Empty ||
            notificationEvent.OfferId == Guid.Empty ||
            notificationEvent.AssignmentId == Guid.Empty)
        {
            return false;
        }

        if (notificationEvent.OccurredAt == default ||
            notificationEvent.OccurredAt.Offset !=
                TimeSpan.Zero)
        {
            return false;
        }

        var expectedKey =
            HelpNotificationEventFactory.BuildDeduplicationKey(
                notificationEvent.EventType,
                notificationEvent.RequestId,
                notificationEvent.OfferId,
                notificationEvent.AssignmentId,
                notificationEvent.RecipientUserId);

        if (!string.Equals(
                notificationEvent.DeduplicationKey,
                expectedKey,
                StringComparison.Ordinal))
        {
            return false;
        }

        if (HelpNotificationEventType.IsInternalEvent(
                notificationEvent.EventType))
        {
            return notificationEvent.RecipientUserId is null &&
                   notificationEvent.ActorUserId.HasValue &&
                   notificationEvent.OfferId is null &&
                   notificationEvent.AssignmentId is null;
        }

        if (!notificationEvent.RecipientUserId.HasValue)
        {
            return false;
        }

        if (notificationEvent.ActorUserId.HasValue &&
            notificationEvent.ActorUserId ==
                notificationEvent.RecipientUserId)
        {
            return false;
        }

        return notificationEvent.EventType switch
        {
            HelpNotificationEventType.OfferCreated =>
                notificationEvent.OfferId.HasValue &&
                notificationEvent.AssignmentId is null &&
                notificationEvent.ActorUserId is null,

            HelpNotificationEventType.AssignmentCreated =>
                notificationEvent.AssignmentId.HasValue &&
                notificationEvent.ActorUserId.HasValue &&
                notificationEvent.OfferId is null,

            HelpNotificationEventType.RequestCompleted =>
                notificationEvent.AssignmentId.HasValue &&
                notificationEvent.ActorUserId.HasValue &&
                notificationEvent.OfferId is null,

            HelpNotificationEventType.RequestCancelled =>
                notificationEvent.OfferId is null,

            _ => false
        };
    }
}
