namespace Solo_Mate_backend.Services.HelpMe.Notifications;

/// <summary>
/// Provisional HelpMe event identifiers.
/// Centralized notification compatibility review is pending.
/// </summary>
public static class HelpNotificationEventType
{
    public const string RequestAvailable =
        "help.request.available";

    public const string OfferCreated =
        "help.offer.created";

    public const string AssignmentCreated =
        "help.assignment.created";

    public const string RequestCompleted =
        "help.request.completed";

    public const string RequestCancelled =
        "help.request.cancelled";

    public static bool IsSupported(string? eventType)
    {
        return eventType is
            RequestAvailable or
            OfferCreated or
            AssignmentCreated or
            RequestCompleted or
            RequestCancelled;
    }

    public static bool IsInternalEvent(string? eventType)
    {
        return eventType == RequestAvailable;
    }
}
