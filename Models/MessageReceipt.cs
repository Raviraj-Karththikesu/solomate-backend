namespace Solo_Mate_backend.Models;

public class MessageReceipt
{
    public Guid MessageId { get; set; }

    public Guid RecipientId { get; set; }

    public DateTimeOffset? DeliveredAt { get; set; }

    public DateTimeOffset? ReadAt { get; set; }
}
