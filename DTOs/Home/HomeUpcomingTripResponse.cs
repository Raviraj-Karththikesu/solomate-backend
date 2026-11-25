namespace Solo_Mate_backend.DTOs.Home;

public sealed class HomeUpcomingTripResponse
{
    public Guid TripId { get; init; }

    public string TripName { get; init; } = string.Empty;

    public DateOnly StartDate { get; init; }

    public DateOnly EndDate { get; init; }
}
