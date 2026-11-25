namespace Solo_Mate_backend.DTOs.Settings;

public sealed class EmergencyContactResponse
{
    public Guid ContactId { get; init; }

    public required string Name { get; init; }

    public required string PhoneNumber { get; init; }

    public required string CountryCode { get; init; }
}
