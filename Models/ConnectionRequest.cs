namespace Solo_Mate_backend.Models;

public class ConnectionRequest
{
    public Guid RequestId { get; set; } = Guid.NewGuid();

    public Guid SenderId { get; set; }

    public Guid RecipientId { get; set; }

    public string PairKey { get; private set; } = string.Empty;

    public string Status { get; set; } = "Pending";

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset? RespondedAt { get; set; }

    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}
