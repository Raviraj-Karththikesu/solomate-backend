using System.ComponentModel.DataAnnotations;
using Solo_Mate_backend.DTOs.Notifications;

namespace Solo_Mate_backend.Services.Notifications.Validation;

public static class NotificationEventValidator
{
    public static void ValidateEvent(
        NotificationEventDto notificationEvent)
    {
        ArgumentNullException.ThrowIfNull(
            notificationEvent);

        NotificationValidator.ValidateId(
            notificationEvent.EventId,
            "EventId");

        NotificationValidator.ValidateId(
            notificationEvent.AggregateId,
            "AggregateId");

        if (notificationEvent.SchemaVersion != 1)
        {
            throw new ValidationException(
                "Unsupported event schema version.");
        }

        NotificationValidator.ValidateRequiredText(
            notificationEvent.EventType,
            "EventType");

        NotificationValidator.ValidateRequiredText(
            notificationEvent.AggregateType,
            "AggregateType");

        if (notificationEvent.EventType.Length > 80)
        {
            throw new ValidationException(
                "Invalid event type length.");
        }

        NotificationValidator.ValidateOptionalId(
            notificationEvent.ActorUserId,
            "ActorUserId");

        NotificationValidator.ValidateUtc(
            notificationEvent.OccurredAt,
            "OccurredAt");

        NotificationValidator.ValidateUtc(
            notificationEvent.ExpiresAt,
            "ExpiresAt");

        if (notificationEvent.ExpiresAt <=
            notificationEvent.OccurredAt)
        {
            throw new ValidationException(
                "Event expiry must follow occurrence.");
        }

        ValidateRecipients(notificationEvent);

        ValidateEventData(notificationEvent);
    }

    private static void ValidateRecipients(
        NotificationEventDto notificationEvent)
    {
        var recipients =
            notificationEvent.RecipientUserIds;

        if (recipients is null)
        {
            throw new ValidationException(
                "Recipient list is required.");
        }

        var uniqueRecipients = new HashSet<Guid>();

        foreach (Guid recipientId in recipients)
        {
            NotificationValidator.ValidateId(
                recipientId, "RecipientUserId");

            if (recipientId ==
                notificationEvent.ActorUserId)
            {
                throw new ValidationException(
                    "Event actor cannot be a recipient.");
            }

            if (!uniqueRecipients.Add(recipientId))
            {
                throw new ValidationException(
                    "Duplicate event recipient.");
            }
        }
    }

    private static void ValidateEventData(
        NotificationEventDto notificationEvent)
    {
        var data = notificationEvent.Data;

        if (data is null)
        {
            throw new ValidationException(
                "Event data is required.");
        }

        NotificationValidator.ValidateOptionalId(
            data.ConnectionRequestId,
            "ConnectionRequestId");

        NotificationValidator.ValidateOptionalId(
            data.ConnectionId,
            "ConnectionId");

        NotificationValidator.ValidateOptionalId(
            data.ConversationId,
            "ConversationId");

        NotificationValidator.ValidateOptionalId(
            data.MessageId,
            "MessageId");

        NotificationValidator.ValidateOptionalId(
            data.HelpRequestId,
            "HelpRequestId");

        NotificationValidator.ValidateOptionalId(
            data.HelpOfferId,
            "HelpOfferId");

        NotificationValidator.ValidateOptionalId(
            data.AssignmentId,
            "AssignmentId");

        // Only documented system events may omit an actor.
        if (notificationEvent.EventType !=
            NotificationEventTypes.HelpRequestAvailable)
        {
            NotificationValidator.ValidateRequiredId(
                notificationEvent.ActorUserId,
                "ActorUserId");
        }

        switch (notificationEvent.EventType)
        {
            case NotificationEventTypes.ConnectionRequested:

                ValidateAggregate(
                    notificationEvent,
                    "ConnectionRequest",
                    data.ConnectionRequestId);

                break;

            case NotificationEventTypes.ConnectionAccepted:

                NotificationValidator.ValidateRequiredId(
                    data.ConnectionRequestId,
                    "ConnectionRequestId");

                ValidateAggregate(
                    notificationEvent,
                    "Connection",
                    data.ConnectionId);

                break;

            case NotificationEventTypes.ChatMessageCreated:

                ValidateAggregate(
                    notificationEvent,
                    "Conversation",
                    data.ConversationId);

                NotificationValidator.ValidateRequiredId(
                    data.MessageId,
                    "MessageId");

                break;

            case NotificationEventTypes.HelpRequestAvailable:

                ValidateAggregate(
                    notificationEvent,
                    "HelpRequest",
                    data.HelpRequestId);

                break;

            case NotificationEventTypes.HelpOfferCreated:

                ValidateAggregate(
                    notificationEvent,
                    "HelpRequest",
                    data.HelpRequestId);

                NotificationValidator.ValidateRequiredId(
                    data.HelpOfferId,
                    "HelpOfferId");

                break;

            case NotificationEventTypes.HelpAssignmentCreated:

                ValidateAggregate(
                    notificationEvent,
                    "HelpRequest",
                    data.HelpRequestId);

                NotificationValidator.ValidateRequiredId(
                    data.AssignmentId,
                    "AssignmentId");

                break;

            case NotificationEventTypes.HelpRequestCompleted:

            case NotificationEventTypes.HelpRequestCancelled:

                ValidateAggregate(
                    notificationEvent,
                    "HelpRequest",
                    data.HelpRequestId);

                break;

            default:

                throw new ValidationException(
                    "Unsupported notification event type.");
        }
    }

    private static void ValidateAggregate(
        NotificationEventDto notificationEvent,
        string expectedType,
        Guid? expectedId)
    {
        NotificationValidator.ValidateRequiredId(
            expectedId,
            expectedType + "Id");

        if (!string.Equals(
            notificationEvent.AggregateType,
            expectedType,
            StringComparison.Ordinal))
        {
            throw new ValidationException(
                "Event aggregate type mismatch.");
        }

        if (notificationEvent.AggregateId != expectedId)
        {
            throw new ValidationException(
                "Event aggregate identifier mismatch.");
        }
    }
}