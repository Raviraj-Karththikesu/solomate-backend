namespace Solo_Mate_backend.DTOs.HelpMe.Requests;

public sealed record UpdateHelpingModeRequestDto
{
    public required bool Enabled { get; init; }

    public required string ExpectedVersion { get; init; }

    public required string IdempotencyKey { get; init; }
}
