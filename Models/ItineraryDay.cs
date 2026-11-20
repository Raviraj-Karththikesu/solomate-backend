namespace Solo_Mate_backend.Models;

public class ItineraryDay
{
    public Guid DayId { get; set; } = Guid.NewGuid();

    public Guid TripId { get; set; }

    public int DayNumber { get; set; }

    public DateOnly LocalDate { get; set; }

    public TimeOnly PlannedStartLocal { get; set; }

    public string? Notes { get; set; }

    public bool IsActive { get; set; }
}
