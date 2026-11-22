using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.DTOs.ConnectMe;

public sealed class EditMessageRequestDto
{
    [Required]
    [StringLength(2000, MinimumLength = 1)]
    public string Content { get; init; } = string.Empty;

    [Required]
    [MinLength(8)]
    [MaxLength(8)]
    public byte[] ExpectedVersion { get; init; } = [];
}