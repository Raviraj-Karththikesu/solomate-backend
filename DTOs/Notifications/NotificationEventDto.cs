namespace Solo_Mate_backend.DTOs.Notifications;

/// <summary>
/// Internal event contract from a trusted backend producer.
/// Not a public API request.
/// </summary>
public sealed class NotificationEventDto
{
    public Guid EventId { get; init; }

    public int SchemaVersion { get; init; } = 1;

    public required string EventType { get; init; }

    public required string AggregateType { get; init; }

    public Guid AggregateId { get; init; }

    public Guid? ActorUserId { get; init; }

    public DateTime OccurredAt { get; init; }

    public DateTime ExpiresAt { get; init; }

    public IReadOnlyList<Guid> RecipientUserIds
    {
        get;
        init;
    } = Array.Empty<Guid>();

    public required NotificationEventDataDto Data { get; init; }
}