namespace Solo_Mate_backend.DTOs.HelpMe.Responses;

public sealed record HelperAvailabilityResponseDto
{
    public required bool HelpingModeEnabled { get; init; }

    public required bool IsAvailable { get; init; }

    public required bool HasUsableLocation { get; init; }

    public DateTimeOffset? LastAvailabilityAt { get; init; }

    public required string Version { get; init; }
}
