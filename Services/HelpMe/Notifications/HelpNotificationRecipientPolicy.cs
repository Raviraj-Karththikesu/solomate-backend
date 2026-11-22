namespace Solo_Mate_backend.Services.HelpMe.Notifications;

public static class HelpNotificationRecipientPolicy
{
    public static HelpNotificationRecipientDecision Evaluate(
        HelpNotificationEvent notificationEvent,
        HelpNotificationRecipientContext context)
    {
        ArgumentNullException.ThrowIfNull(notificationEvent);

        ArgumentNullException.ThrowIfNull(context);

        if (!HelpNotificationEventValidator.IsValid(
                notificationEvent))
        {
            return Deny();
        }

        if (HelpNotificationEventType.IsInternalEvent(
                notificationEvent.EventType))
        {
            return Deny();
        }

        if (context.RecipientUserId == Guid.Empty ||
            notificationEvent.RecipientUserId !=
                context.RecipientUserId)
        {
            return Deny();
        }

        if (!context.IsTraveler ||
            !context.IsAccountActive ||
            context.IsRestricted ||
            context.HasBlockRelationship ||
            !context.IsAuthorizedEventRecipient)
        {
            return Deny();
        }

        if (notificationEvent.ActorUserId ==
            context.RecipientUserId)
        {
            return Deny();
        }

        if (notificationEvent.EventType ==
            HelpNotificationEventType.OfferCreated)
        {
            if (!context.HelpingModeEnabled ||
                !context.IsEligibleForNewOffers ||
                !context.IsOfferStillPendingAndValid)
            {
                return Deny();
            }
        }

        // Helping Mode affects new helper offers only.
        // It does not suppress authorized request updates.

        var canAttemptPush =
            context.HasPushNotificationConsent &&
            context.IsNotificationCategoryEnabled;

        return new HelpNotificationRecipientDecision(
            CanCreateInboxNotification: true,
            CanAttemptPushDelivery: canAttemptPush);
    }

    private static HelpNotificationRecipientDecision Deny()
    {
        return new HelpNotificationRecipientDecision(
            CanCreateInboxNotification: false,
            CanAttemptPushDelivery: false);
    }
}
