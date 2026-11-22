using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.DTOs.Settings;

public sealed class UpdateEmergencyContactRequest
{
    [Required]
    [StringLength(120)]
    public required string Name { get; init; }

    [Required]
    [StringLength(30)]
    public required string PhoneNumber { get; init; }

    [Required]
    [StringLength(2, MinimumLength = 2)]
    [RegularExpression(
        @"\A[A-Z]{2}\z",
        ErrorMessage = "Country code must contain two uppercase ASCII letters.")]
    public required string CountryCode { get; init; }
}
