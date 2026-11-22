namespace Solo_Mate_backend.Models;

public class ReportDecision
{
    public Guid DecisionId { get; init; } = Guid.NewGuid();

    public Guid ReportId { get; init; }

    public Guid AdminUserId { get; init; }

    public string Decision { get; init; } = string.Empty;

    public string Reason { get; init; } = string.Empty;

    public DateTimeOffset CreatedAt { get; init; }
        = DateTimeOffset.UtcNow;
}
