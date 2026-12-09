
namespace Solo_Mate_backend.DTOs.HelpMe.Requests;

public sealed record UpdateHelperAvailabilityRequestDto
{
    public required bool IsAvailable { get; init; }

    public double? Latitude { get; init; }

    public double? Longitude { get; init; }

    public DateTimeOffset? LocationCapturedAt { get; init; }

    public required bool LocationSharingConsent { get; init; }

    public bool ShowApproximateArea { get; init; }

    public required string ExpectedVersion { get; init; }

    public required string IdempotencyKey { get; init; }
}


