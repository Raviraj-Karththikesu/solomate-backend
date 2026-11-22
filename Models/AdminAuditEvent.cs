namespace Solo_Mate_backend.Models;

public class AdminAuditEvent
{
    public Guid AuditId { get; init; } = Guid.NewGuid();

    public Guid ActorUserId { get; init; }

    public string Action { get; init; } = string.Empty;

    public string TargetType { get; init; } = string.Empty;

    public Guid? TargetId { get; init; }

    public DateTimeOffset CreatedAt { get; init; }
        = DateTimeOffset.UtcNow;

    public string? CorrelationId { get; init; }
}
