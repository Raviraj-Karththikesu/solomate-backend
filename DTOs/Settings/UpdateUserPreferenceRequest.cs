using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.DTOs.Settings;

public sealed class UpdateUserPreferenceRequest
{
    [Required]
    [StringLength(10)]
    public required string PreferredLanguageCode { get; init; }

    [Required]
    [StringLength(20)]
    [RegularExpression(
        @"\A(System|Light|Dark)\z",
        ErrorMessage = "Theme must be System, Light or Dark.")]
    public required string Theme { get; init; }
}
