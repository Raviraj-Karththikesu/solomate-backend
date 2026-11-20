namespace Solo_Mate_backend.Models;

public class ActivitySelection
{
    public Guid SelectionId { get; set; } = Guid.NewGuid();

    public Guid TripId { get; set; }

    public Guid InterestId { get; set; }

    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}
