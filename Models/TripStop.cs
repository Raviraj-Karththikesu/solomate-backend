namespace Solo_Mate_backend.Models;

public class TripStop
{
    public Guid TripStopId { get; set; } = Guid.NewGuid();

    public Guid TripId { get; set; }

    public Guid DayId { get; set; }

    public Guid AttractionId { get; set; }

    public int SortOrder { get; set; }

    public int VisitMinutes { get; set; }

    public DateTimeOffset? PlannedArrivalUtc { get; set; }

    public DateTimeOffset? PlannedDepartureUtc { get; set; }

    public string? Notes { get; set; }

    public string StopStatus { get; set; } = string.Empty;
}
