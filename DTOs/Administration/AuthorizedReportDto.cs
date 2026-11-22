namespace Solo_Mate_backend.DTOs.Administration;

public sealed class AuthorizedReportDto
{
    public Guid ReportId { get; init; }

    public string Origin { get; init; }
        = string.Empty;

    public string Category { get; init; }
        = string.Empty;

    public string CaseStatus { get; init; }
        = "Open";

    public DateTime CreatedAt { get; init; }

    // Singular evidence reference from the shared Report; not a chat access grant.
    public Guid? MessageId { get; init; }

    public string? PermittedEvidenceSummary { get; init; }

    public IReadOnlyList<RestrictedReportEvidenceDto>
        Evidence
    { get; init; }
        = Array.Empty<RestrictedReportEvidenceDto>();

    public required byte[] Version { get; init; }
}
