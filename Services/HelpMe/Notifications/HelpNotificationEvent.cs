namespace Solo_Mate_backend.Services.HelpMe.Notifications;

/// <summary>
/// Database-independent event contract.
/// Not a database entity or an external push message.
/// </summary>
public sealed record HelpNotificationEvent
{
    public required Guid EventId { get; init; }

    public required string EventType { get; init; }

    public required Guid RequestId { get; init; }

    public Guid? OfferId { get; init; }

    public Guid? AssignmentId { get; init; }

    public Guid? ActorUserId { get; init; }

    public Guid? RecipientUserId { get; init; }

    public required DateTimeOffset OccurredAt { get; init; }

    public required string DeduplicationKey { get; init; }
}
