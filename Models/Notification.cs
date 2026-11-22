namespace Solo_Mate_backend.Models;

public class Notification
{
    public Guid NotificationId { get; init; } = Guid.NewGuid();

    public Guid EventId { get; init; }

    public Guid RecipientUserId { get; init; }

    public string Category { get; init; } = string.Empty;

    public string Summary { get; init; } = string.Empty;

    public string TargetType { get; init; } = string.Empty;

    public Guid TargetId { get; init; }

    // Database-generated inbox high-water sequence.
    // Snapshot correctness requires serialized insertion.
    public long InboxSequence { get; private set; }

    public DateTimeOffset CreatedAt { get; init; }
        = DateTimeOffset.UtcNow;

    public DateTimeOffset ExpiresAt { get; init; }

    public DateTimeOffset? ReadAt { get; set; }
}
