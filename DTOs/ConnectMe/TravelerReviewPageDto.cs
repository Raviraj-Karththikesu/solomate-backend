using System.Collections.Generic;

namespace Solo_Mate_backend.DTOs.ConnectMe;

public sealed class TravelerReviewPageDto
{
    public IReadOnlyList<TravelerReviewResponseDto> Reviews
    { get; init; } = new List<TravelerReviewResponseDto>();

    public string? NextCursor { get; init; }
}