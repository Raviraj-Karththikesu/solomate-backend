using Solo_Mate_backend.Services.HelpMe.Lifecycle;

namespace Solo_Mate_backend.DTOs.HelpMe.Responses;

public sealed record HelpRequestResponseDto
{
    public required Guid RequestId { get; init; }

    public required string CategoryCode { get; init; }

    public required string Urgency { get; init; }

    public required string Details { get; init; }

    public required HelpRequestStatus Status { get; init; }

    public required DateTimeOffset CreatedAt { get; init; }

    public DateTimeOffset? UpdatedAt { get; init; }

    public DateTimeOffset? ExpiresAt { get; init; }

    public HelpLocationResponseDto? Location { get; init; }

    public AssignmentResponseDto? Assignment { get; init; }

    public required string Version { get; init; }
}
