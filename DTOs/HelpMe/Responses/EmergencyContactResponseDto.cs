namespace Solo_Mate_backend.DTOs.HelpMe.Responses;

public sealed record EmergencyContactResponseDto
{
    public required Guid ContactId { get; init; }

    public required string CountryCode { get; init; }

    public required string ServiceName { get; init; }

    public required string Phone { get; init; }

    public required DateTimeOffset VerifiedAt { get; init; }
}
