namespace Solo_Mate_backend.DTOs.HelpMe.Requests;

public sealed record CreateHelpRequestDto
{
    public required string CategoryCode { get; init; }

    public required string Urgency { get; init; }

    public required string Details { get; init; }

    public string? LocationLabel { get; init; }

    public double? Latitude { get; init; }

    public double? Longitude { get; init; }

    public DateTimeOffset? LocationCapturedAt { get; init; }

    public required bool LocationSharingConsent { get; init; }

    public required string IdempotencyKey { get; init; }
}
