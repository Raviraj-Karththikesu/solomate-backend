using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.DTOs.Profile;

public sealed class UpdateProfileRequest
{
    [StringLength(500)]
    public string? Bio { get; init; }

    [StringLength(2, MinimumLength = 2)]
    [RegularExpression(@"\A[A-Z]{2}\z",
        ErrorMessage = "Country code must contain two uppercase letters.")]
    public string? CountryCode { get; init; }

    [Required]
    public required IReadOnlyCollection<string> Languages
    {
        get;
        init;
    }

    [Required]
    [StringLength(12, MinimumLength = 12)]
    public string RowVersion { get; init; } = string.Empty;
}
