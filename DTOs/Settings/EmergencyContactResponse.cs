namespace Solo_Mate_backend.DTOs.Settings;

public sealed class EmergencyContactResponse
{
    public Guid ContactId { get; init; }

    public string FullName { get; init; } = string.Empty;

    public string PhoneNumber { get; init; } = string.Empty;

    public string? Relationship { get; init; }

    public DateTime CreatedAtUtc { get; init; }

    public DateTime? UpdatedAtUtc { get; init; }
}
