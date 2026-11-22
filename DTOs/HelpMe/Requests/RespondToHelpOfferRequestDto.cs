namespace Solo_Mate_backend.DTOs.HelpMe.Requests;

public sealed record RespondToHelpOfferRequestDto
{
    public required Guid OfferId { get; init; }

    public required bool Accept { get; init; }

    public required string ExpectedVersion { get; init; }

    public required string IdempotencyKey { get; init; }
}
