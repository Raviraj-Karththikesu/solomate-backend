namespace Solo_Mate_backend.DTOs.Administration;

public sealed class ReportStartReviewDto
{
    public Guid ReportId { get; init; }

    public string CaseStatus { get; init; } = "Reviewing";

    public required byte[] Version { get; init; }
}
