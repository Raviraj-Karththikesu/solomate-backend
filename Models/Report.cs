namespace Solo_Mate_backend.Models;

public class Report
{
    public Guid ReportId { get; set; } = Guid.NewGuid();

    public Guid ReporterId { get; init; }

    public Guid ReportedUserId { get; init; }

    public Guid? MessageId { get; init; }

    public string Origin { get; init; } = string.Empty;

    public string Category { get; init; } = string.Empty;

    public string? Details { get; init; }

    public string Status { get; set; } = "Open";

    public DateTimeOffset CreatedAt { get; init; }
        = DateTimeOffset.UtcNow;

    public DateTimeOffset UpdatedAtUtc { get; set; }
        = DateTimeOffset.UtcNow;

    public byte[] RowVersion { get; set; }
        = Array.Empty<byte>();
}
