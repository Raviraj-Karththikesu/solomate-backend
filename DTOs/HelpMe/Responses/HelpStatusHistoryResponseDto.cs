using Solo_Mate_backend.Services.HelpMe.Lifecycle;

namespace Solo_Mate_backend.DTOs.HelpMe.Responses;

public sealed record HelpStatusHistoryResponseDto
{
    public required Guid HistoryId { get; init; }

    public required Guid RequestId { get; init; }

    public HelpRequestStatus? FromStatus { get; init; }

    public required HelpRequestStatus ToStatus { get; init; }

    public required DateTimeOffset OccurredAt { get; init; }
}
