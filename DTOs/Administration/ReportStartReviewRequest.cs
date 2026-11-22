using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.DTOs.Administration;

public sealed class ReportStartReviewRequest
{
    [Required]
    [MinLength(8)]
    [MaxLength(8)]
    public byte[]? ExpectedVersion { get; init; }
}
