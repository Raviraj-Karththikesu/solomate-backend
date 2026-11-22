using Solo_Mate_backend.Services.HelpMe.Lifecycle;

namespace Solo_Mate_backend.DTOs.HelpMe.Responses;

public sealed record AssignmentResponseDto
{
    public required Guid AssignmentId { get; init; }

    public required Guid RequestId { get; init; }

    public required Guid HelperUserId { get; init; }

    public required string HelperDisplayName { get; init; }

    public required AssignmentStatus Status { get; init; }

    public required DateTimeOffset AssignedAt { get; init; }

    public DateTimeOffset? ArrivedAt { get; init; }

    public DateTimeOffset? CompletedAt { get; init; }

    public required string Version { get; init; }
}
