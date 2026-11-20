using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.DTOs.Settings;

public sealed class UpdateUserPreferenceRequest
{
    [Required]
    [StringLength(35)]
    public required string PreferredLanguageCode
    {
        get;
        init;
    }

    [Required]
    [RegularExpression(
        @"\A(System|Light|Dark)\z",
        ErrorMessage = "Theme must be System, Light or Dark.")]
    public required string Theme { get; init; }

    public required bool LocationPreferenceEnabled
    {
        get;
        init;
    }
}
