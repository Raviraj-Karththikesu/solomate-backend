
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace Solo_Mate_backend.DTOs.Administration;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed class UserStatusRequest
{
    [Required]
    [RegularExpression("^(Active|Restricted)$")]
    public string TargetStatus { get; init; }
        = string.Empty;

    [Required]
    [StringLength(1000)]
    public string Reason { get; init; }
        = string.Empty;

    [Required]
    [MinLength(8)]
    [MaxLength(8)]
    public byte[]? ExpectedVersion { get; init; }
}
