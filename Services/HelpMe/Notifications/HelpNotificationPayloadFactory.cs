namespace Solo_Mate_backend.Services.HelpMe.Notifications;

public static class HelpNotificationPayloadFactory
{
    public static HelpPublicNotificationPayload?
        CreateForPush(
            HelpNotificationEvent notificationEvent,
            HelpNotificationRecipientContext context)
    {
        ArgumentNullException.ThrowIfNull(notificationEvent);

        ArgumentNullException.ThrowIfNull(context);

        var decision =
            HelpNotificationRecipientPolicy.Evaluate(
                notificationEvent,
                context);

        if (!decision.CanAttemptPushDelivery)
        {
            return null;
        }

        return notificationEvent.EventType switch
        {
            HelpNotificationEventType.OfferCreated =>
                Create(
                    notificationEvent.EventType,
                    "New help request",
                    "Open SoloMate to view your help offer."),

            HelpNotificationEventType.AssignmentCreated =>
                Create(
                    notificationEvent.EventType,
                    "Helper assigned",
                    "Open SoloMate to view your request update."),

            HelpNotificationEventType.RequestCompleted =>
                Create(
                    notificationEvent.EventType,
                    "Help request completed",
                    "Open SoloMate to view your request status."),

            HelpNotificationEventType.RequestCancelled =>
                Create(
                    notificationEvent.EventType,
                    "Help request cancelled",
                    "Open SoloMate to view your request status."),

            _ => null
        };
    }

    private static HelpPublicNotificationPayload Create(
        string eventType,
        string title,
        string message)
    {
        return new HelpPublicNotificationPayload
        {
            EventType = eventType,
            Title = title,
            Message = message
        };
    }
}
