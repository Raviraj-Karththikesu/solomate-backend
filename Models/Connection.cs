namespace Solo_Mate_backend.Models;

public class Connection
{
    public Guid ConnectionId { get; set; } = Guid.NewGuid();

    public Guid UserLowId { get; set; }

    public Guid UserHighId { get; set; }

    public Guid AcceptedRequestId { get; set; }

    public string Status { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public long LastMessageSequence { get; set; }

    public long LastChangeSequence { get; set; }
}
