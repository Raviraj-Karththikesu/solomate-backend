namespace Solo_Mate_backend.Models;

public class ChangeFeed
{
    public Guid ChangeId { get; set; } = Guid.NewGuid();

    public Guid ConnectionId { get; set; }

    public Guid? AudienceUserId { get; set; }

    public long ChangeSequence { get; set; }

    public string EventType { get; set; } = string.Empty;

    public Guid? MessageId { get; set; }

    public string? PayloadJson { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
