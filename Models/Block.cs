namespace Solo_Mate_backend.Models;

public class Block
{
    public Guid BlockId { get; set; } = Guid.NewGuid();

    public Guid BlockerId { get; set; }

    public Guid BlockedId { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
