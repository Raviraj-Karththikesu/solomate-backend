namespace Solo_Mate_backend.Models;

public class AuthAuditEvent
{
    public Guid EventId { get; set; } = Guid.NewGuid();

    public Guid? UserId { get; set; }

    public string EventType { get; set; } = string.Empty;

    public string Result { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
