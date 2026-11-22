namespace Solo_Mate_backend.DTOs.Notifications;

public static class NotificationEventTypes
{
    public const string ConnectionRequested =
        "connection.requested";

    public const string ConnectionAccepted =
        "connection.accepted";

    public const string ChatMessageCreated =
        "chat.message.created";

    public const string HelpRequestAvailable =
        "help.request.available";

    public const string HelpOfferCreated =
        "help.offer.created";

    public const string HelpAssignmentCreated =
        "help.assignment.created";

    public const string HelpRequestCompleted =
        "help.request.completed";

    public const string HelpRequestCancelled =
        "help.request.cancelled";
}