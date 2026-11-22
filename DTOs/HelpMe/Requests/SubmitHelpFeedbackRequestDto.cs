namespace Solo_Mate_backend.DTOs.HelpMe.Requests;

public sealed record SubmitHelpFeedbackRequestDto
{
    public required Guid RequestId { get; init; }

    public required int Stars { get; init; }

    public string? Comment { get; init; }

    public required string IdempotencyKey { get; init; }
}
