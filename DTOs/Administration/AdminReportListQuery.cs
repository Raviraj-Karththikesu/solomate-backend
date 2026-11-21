
using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.DTOs.Administration;

public sealed class AdminReportListQuery
{
    public string? Origin { get; set; }

    public string? Category { get; set; }

    [RegularExpression(
        "^(Open|Reviewing|Resolved|Dismissed)$")]
    public string? CaseStatus { get; set; }

    [Required]
    [RegularExpression("^(newest|oldest)$")]
    public string Sort { get; set; } = "newest";

    [Range(1, int.MaxValue)]
    public int Page { get; set; } = 1;

    [Range(1, 100)]
    public int PageSize { get; set; } = 20;
}
