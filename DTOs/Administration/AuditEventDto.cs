namespace Solo_Mate_backend.DTOs.Administration;

public sealed class AuditEventDto
{
    public Guid AuditId { get; init; }

    public Guid ActorUserId { get; init; }

    public required string Action { get; init; }

    public required string TargetType { get; init; }

    public Guid? TargetId { get; init; }

    public DateTimeOffset CreatedAt { get; init; }
}