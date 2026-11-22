using Solo_Mate_backend.Services.HelpMe.Lifecycle;

namespace Solo_Mate_backend.DTOs.HelpMe.Requests;

public sealed record UpdateAssignmentProgressRequestDto
{
    public required Guid AssignmentId { get; init; }

    public required AssignmentStatus NewStatus { get; init; }

    public required string ExpectedVersion { get; init; }

    public required string IdempotencyKey { get; init; }
}
