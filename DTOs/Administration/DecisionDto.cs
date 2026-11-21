
namespace Solo_Mate_backend.DTOs.Administration;

public sealed class DecisionDto
{
    public Guid DecisionId { get; init; }

    public Guid ReportId { get; init; }

    public string Decision { get; init; }
        = string.Empty;

    public string CaseStatus { get; init; }
        = string.Empty;

    public DateTime DecidedAt { get; init; }

    public required byte[] RowVersion { get; init; }
}
