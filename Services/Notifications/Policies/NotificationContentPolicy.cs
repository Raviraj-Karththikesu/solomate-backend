using Solo_Mate_backend.DTOs.Notifications;

namespace Solo_Mate_backend.Services.Notifications.Policies;

public sealed record NotificationContent(string Category, string Summary, string TargetType, Guid TargetId);

/// <summary>
/// Maps a trusted event to its inbox record (Task 07 sections 07 and 09). Summaries are
/// generic: no chat text, precise location, phone number or assistance description.
/// Category values are stable machine identifiers; display text is localized by clients.
/// </summary>
public static class NotificationContentPolicy
{
    public const string ConnectMeCategory = "connect_me";
    public const string ChatCategory = "chat";
    public const string HelpMeCategory = "help_me";

    public static NotificationContent? Create(string eventType, NotificationEventDataDto data)
    {
        ArgumentNullException.ThrowIfNull(data);
        return eventType switch
        {
            NotificationEventTypes.ConnectionRequested when data.ConnectionRequestId is Guid id =>
                new(ConnectMeCategory, "You have a new connection request.", "ConnectionRequest", id),
            NotificationEventTypes.ConnectionAccepted when data.ConnectionId is Guid id =>
                new(ConnectMeCategory, "Your connection request was accepted.", "Connection", id),
            NotificationEventTypes.ChatMessageCreated when data.ConversationId is Guid id =>
                new(ChatCategory, "You have a new message.", "Conversation", id),
            NotificationEventTypes.HelpOfferCreated when data.HelpOfferId is Guid id =>
                new(HelpMeCategory, "A traveler nearby needs help.", "HelpOffer", id),
            NotificationEventTypes.HelpAssignmentCreated when data.HelpRequestId is Guid id =>
                new(HelpMeCategory, "A helper accepted your request.", "HelpRequest", id),
            NotificationEventTypes.HelpRequestCompleted when data.HelpRequestId is Guid id =>
                new(HelpMeCategory, "A help request was completed.", "HelpRequest", id),
            NotificationEventTypes.HelpRequestCancelled when data.HelpRequestId is Guid id =>
                new(HelpMeCategory, "A help request was cancelled.", "HelpRequest", id),
            // help.request.available is an internal matching signal: no inbox record.
            _ => null
        };
    }

    public static string CategoryFor(string eventType) => eventType switch
    {
        NotificationEventTypes.ChatMessageCreated => ChatCategory,
        NotificationEventTypes.ConnectionRequested or NotificationEventTypes.ConnectionAccepted => ConnectMeCategory,
        _ => HelpMeCategory
    };

    /// <summary>Generic push text for an event type (identical to the inbox summary).</summary>
    public static string SummaryFor(string eventType) =>
        Create(eventType, new NotificationEventDataDto
        {
            ConnectionRequestId = Guid.Empty, ConnectionId = Guid.Empty, ConversationId = Guid.Empty,
            HelpOfferId = Guid.Empty, HelpRequestId = Guid.Empty
        })?.Summary ?? "You have an update.";
}
