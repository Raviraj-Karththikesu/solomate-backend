using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.DTOs.Profile;

public sealed class UpdateProfileRequest
{
    [Required]
    [StringLength(120)]
    public required string DisplayName { get; init; }

    [Required]
    [StringLength(2, MinimumLength = 2)]
    [RegularExpression(@"\A[A-Z]{2}\z")]
    public required string CountryCode { get; init; }

    [StringLength(100)]
    public string? City { get; init; }

    [StringLength(500)]
    public string? Bio { get; init; }

    [Required]
    [StringLength(12, MinimumLength = 12)]
    public required string RowVersion { get; init; }
}
