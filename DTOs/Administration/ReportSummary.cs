
namespace Solo_Mate_backend.DTOs.Administration;

public sealed class ReportSummary
{
    public Guid ReportId { get; init; }

    public string Origin { get; init; }
        = string.Empty;

    public string Category { get; init; }
        = string.Empty;

    public string CaseStatus { get; init; }
        = "Open";

    public DateTime CreatedAt { get; init; }
}
