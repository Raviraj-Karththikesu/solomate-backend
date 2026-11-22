namespace Solo_Mate_backend.Models;

public class MessageVisibility
{
    public Guid MessageId { get; set; }

    public Guid UserId { get; set; }

    public DateTimeOffset HiddenAt { get; set; } = DateTimeOffset.UtcNow;
}
