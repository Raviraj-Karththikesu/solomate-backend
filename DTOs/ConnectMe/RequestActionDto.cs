using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.DTOs.ConnectMe;

public sealed class RequestActionDto
{
    [Required]
    [MinLength(8)]
    [MaxLength(8)]
    public byte[] ExpectedVersion { get; init; } = [];
}