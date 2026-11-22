namespace Solo_Mate_backend.Models;

public class Message
{
    public Guid MessageId { get; set; } = Guid.NewGuid();

    public Guid ConnectionId { get; init; }

    public Guid SenderId { get; init; }

    public Guid ClientMessageId { get; init; }

    public byte[] RequestHash { get; init; } = Array.Empty<byte>();

    public long Sequence { get; init; }

    public string Kind { get; init; } = string.Empty;

    public string? Text { get; set; }

    public string? PayloadJson { get; set; }

    public DateTimeOffset SentAt { get; init; } = DateTimeOffset.UtcNow;

    public DateTimeOffset? EditedAt { get; set; }

    public Guid? ReplyToMessageId { get; init; }

    public DateTimeOffset? DeletedForEveryoneAt { get; set; }

    public bool IsForwarded { get; init; }

    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}
