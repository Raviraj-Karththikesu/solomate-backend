using Solo_Mate_backend.Services.HelpMe.Lifecycle;

namespace Solo_Mate_backend.DTOs.HelpMe.Responses;

public sealed record HelpOfferResponseDto
{
    public required Guid OfferId { get; init; }

    public required Guid RequestId { get; init; }

    public required string CategoryCode { get; init; }

    public required string Urgency { get; init; }

    public string? ApproximateLocationLabel { get; init; }

    public required HelpOfferStatus Status { get; init; }

    public required DateTimeOffset SentAt { get; init; }

    public required DateTimeOffset ExpiresAt { get; init; }

    public DateTimeOffset? RespondedAt { get; init; }

    public required string Version { get; init; }
}
