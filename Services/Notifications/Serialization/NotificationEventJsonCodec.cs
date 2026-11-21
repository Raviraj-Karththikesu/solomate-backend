using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Solo_Mate_backend.DTOs.Notifications;
using Solo_Mate_backend.Services.Notifications.Validation;

namespace Solo_Mate_backend.Services.Notifications.Serialization;

/// <summary>
/// Canonical Task 07 schema-version-1 event data codec.
/// Use this codec at the trusted producer/outbox boundary.
/// Direct serialization of internal event DTOs is not
/// the approved wire format.
/// </summary>
public static class NotificationEventJsonCodec
{
    public static string SerializeData(
        NotificationEventDto notificationEvent)
    {
        NotificationEventValidator.ValidateEvent(
            notificationEvent);

        var data = notificationEvent.Data;

        var output = new Dictionary<string, Guid>();

        switch (notificationEvent.EventType)
        {
            case NotificationEventTypes.ConnectionRequested:

                AddRequired(
                    output, "requestId",
                    data.ConnectionRequestId);

                break;

            case NotificationEventTypes.ConnectionAccepted:

                AddRequired(
                    output, "requestId",
                    data.ConnectionRequestId);

                AddRequired(
                    output, "connectionId",
                    data.ConnectionId);

                break;

            case NotificationEventTypes.ChatMessageCreated:

                AddRequired(
                    output, "conversationId",
                    data.ConversationId);

                AddRequired(
                    output, "messageId",
                    data.MessageId);

                break;

            case NotificationEventTypes.HelpRequestAvailable:

                AddRequired(
                    output, "requestId",
                    data.HelpRequestId);

                break;

            case NotificationEventTypes.HelpOfferCreated:

                AddRequired(
                    output, "requestId",
                    data.HelpRequestId);

                AddRequired(
                    output, "offerId",
                    data.HelpOfferId);

                break;

            case NotificationEventTypes.HelpAssignmentCreated:

                AddRequired(
                    output, "requestId",
                    data.HelpRequestId);

                AddRequired(
                    output, "assignmentId",
                    data.AssignmentId);

                break;

            case NotificationEventTypes.HelpRequestCompleted:

            case NotificationEventTypes.HelpRequestCancelled:

                AddRequired(
                    output, "requestId",
                    data.HelpRequestId);

                if (data.AssignmentId.HasValue)
                {
                    AddRequired(
                        output, "assignmentId",
                        data.AssignmentId);
                }

                break;

            default:

                throw new ValidationException(
                    "Unsupported notification event type.");
        }

        return JsonSerializer.Serialize(output);
    }

    public static NotificationEventDataDto DeserializeData(
        string eventType,
        string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new ValidationException(
                "Event data is required.");
        }

        try
        {
            using var document = JsonDocument.Parse(json);

            if (document.RootElement.ValueKind !=
                JsonValueKind.Object)
            {
                throw new ValidationException(
                    "Event data must be an object.");
            }

            string[] required = eventType switch
            {
                NotificationEventTypes.ConnectionRequested =>
                    new[] { "requestId" },

                NotificationEventTypes.ConnectionAccepted =>
                    new[] { "requestId", "connectionId" },

                NotificationEventTypes.ChatMessageCreated =>
                    new[] { "conversationId", "messageId" },

                NotificationEventTypes.HelpRequestAvailable =>
                    new[] { "requestId" },

                NotificationEventTypes.HelpOfferCreated =>
                    new[] { "requestId", "offerId" },

                NotificationEventTypes.HelpAssignmentCreated =>
                    new[] { "requestId", "assignmentId" },

                NotificationEventTypes.HelpRequestCompleted or
                NotificationEventTypes.HelpRequestCancelled =>
                    new[] { "requestId" },

                _ => throw new ValidationException(
                    "Unsupported notification event type.")
            };

            var allowed = new HashSet<string>(
                required,
                StringComparer.Ordinal);

            if (eventType is
                NotificationEventTypes.HelpRequestCompleted or
                NotificationEventTypes.HelpRequestCancelled)
            {
                allowed.Add("assignmentId");
            }

            var values = new Dictionary<string, Guid>(
                StringComparer.Ordinal);

            foreach (var property in
                document.RootElement.EnumerateObject())
            {
                if (!allowed.Contains(property.Name))
                {
                    throw new ValidationException(
                        "Unexpected event data field.");
                }

                if (property.Value.ValueKind !=
                    JsonValueKind.String ||
                    !property.Value.TryGetGuid(out Guid id) ||
                    id == Guid.Empty)
                {
                    throw new ValidationException(
                        "Invalid event data identifier.");
                }

                if (!values.TryAdd(property.Name, id))
                {
                    throw new ValidationException(
                        "Duplicate event data field.");
                }
            }

            foreach (string field in required)
            {
                if (!values.ContainsKey(field))
                {
                    throw new ValidationException(
                        "Required event data field missing.");
                }
            }

            Guid? Get(string field)
            {
                return values.TryGetValue(
                    field, out Guid id)
                    ? id
                    : null;
            }

            bool connectionEvent = eventType is
                NotificationEventTypes.ConnectionRequested or
                NotificationEventTypes.ConnectionAccepted;

            bool chatEvent = eventType ==
                NotificationEventTypes.ChatMessageCreated;

            return new NotificationEventDataDto
            {
                ConnectionRequestId = connectionEvent
                    ? Get("requestId")
                    : null,

                HelpRequestId =
                    !connectionEvent && !chatEvent
                        ? Get("requestId")
                        : null,

                ConnectionId = Get("connectionId"),

                ConversationId = Get("conversationId"),

                MessageId = Get("messageId"),

                HelpOfferId = Get("offerId"),

                AssignmentId = Get("assignmentId")
            };
        }
        catch (JsonException)
        {
            throw new ValidationException(
                "Malformed notification event data.");
        }
    }

    private static void AddRequired(
        Dictionary<string, Guid> output,
        string name,
        Guid? value)
    {
        NotificationValidator.ValidateRequiredId(
            value, name);

        output.Add(name, value!.Value);
    }
}