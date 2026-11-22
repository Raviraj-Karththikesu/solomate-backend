namespace Solo_Mate_backend.Models;

public class OutboxEvent
{
    public Guid EventId { get; init; } = Guid.NewGuid();

    public int SchemaVersion { get; init; } = 1;

    public string EventType { get; init; } = string.Empty;

    public string AggregateType { get; init; } = string.Empty;

    public Guid AggregateId { get; init; }

    public Guid? ActorUserId { get; init; }

    public string RecipientUserIdsJson { get; init; } = "[]";

    public string DataJson { get; init; } = "{}";

    public DateTimeOffset OccurredAt { get; init; }

    public DateTimeOffset ExpiresAt { get; init; }

    public string ProcessingStatus { get; set; } = "Pending";

    public int RetryCount { get; set; }

    public DateTimeOffset? NextAttemptAt { get; set; }

    public Guid? LeaseOwner { get; set; }

    public DateTimeOffset? LeaseUntil { get; set; }

    public DateTimeOffset? ProcessedAt { get; set; }

    public string? FailureCode { get; set; }

    public DateTimeOffset CreatedAt { get; init; }
        = DateTimeOffset.UtcNow;

    public DateTimeOffset UpdatedAt { get; set; }
        = DateTimeOffset.UtcNow;

    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}
