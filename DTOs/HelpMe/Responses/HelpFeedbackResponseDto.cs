namespace Solo_Mate_backend.DTOs.HelpMe.Responses;

public sealed record HelpFeedbackResponseDto
{
    public required Guid FeedbackId { get; init; }

    public required Guid RequestId { get; init; }

    public required int Stars { get; init; }

    public string? Comment { get; init; }

    public required DateTimeOffset CreatedAt { get; init; }
}
