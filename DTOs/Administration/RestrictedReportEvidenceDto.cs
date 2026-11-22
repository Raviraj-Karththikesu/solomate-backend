
namespace Solo_Mate_backend.DTOs.Administration;

public sealed class RestrictedReportEvidenceDto
{
    public Guid EvidenceId { get; init; }

    public Guid ReportId { get; init; }

    public string EvidenceType { get; init; }
        = string.Empty;

    public string? PermittedSummary { get; init; }
}
