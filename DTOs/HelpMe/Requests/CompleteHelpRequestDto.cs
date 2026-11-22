namespace Solo_Mate_backend.DTOs.HelpMe.Requests;

public sealed record CompleteHelpRequestDto
{
    public required Guid RequestId { get; init; }

    public required string ExpectedVersion { get; init; }

    public required string IdempotencyKey { get; init; }
}
