namespace Solo_Mate_backend.DTOs.HelpMe.Responses;

public sealed record NearbyHelperResponseDto
{
    public required Guid HelperUserId { get; init; }

    public required string DisplayName { get; init; }

    public string? ProfileImageUrl { get; init; }

    public string? ApproximateLocationLabel { get; init; }

    public double? ApproximateDistanceKm { get; init; }

    public string DistanceType { get; } =
        "STRAIGHT_LINE";
}
