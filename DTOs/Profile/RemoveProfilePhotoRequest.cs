using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.DTOs.Profile;

public sealed class RemoveProfilePhotoRequest
{
    [Required]
    [StringLength(12, MinimumLength = 12)]
    public string RowVersion { get; init; } = string.Empty;
}
