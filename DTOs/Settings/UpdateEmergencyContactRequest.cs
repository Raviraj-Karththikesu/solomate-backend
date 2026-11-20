using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.DTOs.Settings;

public sealed class UpdateEmergencyContactRequest
{
    [Required]
    [StringLength(150)]
    public required string FullName { get; init; }

    [Required]
    [StringLength(20)]
    public required string PhoneNumber { get; init; }

    [StringLength(50)]
    public string? Relationship { get; init; }
}
