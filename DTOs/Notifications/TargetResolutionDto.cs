namespace Solo_Mate_backend.DTOs.Notifications;

public sealed class TargetResolutionDto
{
    public string? TargetType { get; init; }

    public Guid? TargetId { get; init; }

    public bool Available { get; init; }
}