namespace Solo_Mate_backend.Services.HelpMe.Notifications;

/// <summary>
/// Minimal client-facing notification payload.
/// No private identity or location fields.
/// </summary>
public sealed record HelpPublicNotificationPayload
{
    public required string EventType { get; init; }

    public required string Title { get; init; }

    public required string Message { get; init; }
}
