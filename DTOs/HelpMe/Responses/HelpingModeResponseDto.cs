namespace Solo_Mate_backend.DTOs.HelpMe.Responses;

public sealed record HelpingModeResponseDto
{
    public required bool Enabled { get; init; }

    public required bool IsAvailable { get; init; }

    public required bool HasActiveAssignment { get; init; }

    public required bool RequiresAssignmentResolution
    {
        get;
        init;
    }

    public DateTimeOffset? ModeChangedAt { get; init; }

    public required string Version { get; init; }
}
