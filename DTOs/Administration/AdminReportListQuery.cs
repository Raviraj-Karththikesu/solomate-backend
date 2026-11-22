using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.DTOs.Administration;

public sealed class AdminReportListQuery : IValidatableObject
{
    [StringLength(32)]
    public string? Origin { get; set; }

    [StringLength(80)]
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

    public IEnumerable<ValidationResult> Validate(
        ValidationContext validationContext)
    {
        if (Page < 1 || PageSize < 1 || PageSize > 100)
        {
            yield break; // Individual attributes reject these inputs.
        }

        long offset = ((long)Page - 1) * PageSize;
        if (offset > int.MaxValue || offset + PageSize > int.MaxValue)
        {
            yield return new ValidationResult(
                "Pagination range exceeds the supported limit.",
                new[] { nameof(Page), nameof(PageSize) });
        }
    }
}
