using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.DTOs.Administration;

public sealed class ReportDecisionRequest
{
    [Required]
    [RegularExpression("^(Resolved|Dismissed)$")]
    public string Decision { get; init; }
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
