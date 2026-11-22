
using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.DTOs.Administration;

public sealed class UserStatusRequest
{
    [Required]
    [RegularExpression("^(Active|Restricted)$")]
    public string TargetStatus { get; init; }
        = string.Empty;

    [Required]
    public string Reason { get; init; }
        = string.Empty;

    [Required]
    [MinLength(8)]
    [MaxLength(8)]
    public byte[]? ExpectedVersion { get; init; }
}
