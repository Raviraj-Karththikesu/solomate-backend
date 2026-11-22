using System;

namespace Solo_Mate_backend.DTOs.ConnectMe;

public sealed class TravelerReviewResponseDto
{
    public Guid ReviewId { get; init; }

    public Guid ReviewerId { get; init; }

    public string ReviewerName { get; init; } = string.Empty;

    public Guid TravelerId { get; init; }

    public int Rating { get; init; }

    public string? Comment { get; init; }

    public DateTime CreatedAt { get; init; }
}