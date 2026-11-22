namespace Solo_Mate_backend.Models;

public class PersonalEmergencyContact
{
    public Guid ContactId { get; set; } = Guid.NewGuid();

    public Guid OwnerUserId { get; set; }

    public string Name { get; set; } = string.Empty;

    public string PhoneNumber { get; set; } = string.Empty;

    public string CountryCode { get; set; } = string.Empty;
}
