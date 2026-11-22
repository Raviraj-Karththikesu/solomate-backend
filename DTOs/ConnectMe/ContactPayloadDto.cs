using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.DTOs.ConnectMe;

public sealed class ContactPayloadDto
{
    [Required]
    [StringLength(100)]
    public string DisplayName { get; init; } = string.Empty;

    [Required]
    [StringLength(32)]
    public string PhoneNumber { get; init; } = string.Empty;
}