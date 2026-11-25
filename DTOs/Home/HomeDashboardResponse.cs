namespace Solo_Mate_backend.DTOs.Home;

public sealed class HomeDashboardResponse
{
    public required HomeTravelerResponse Traveler
    {
        get;
        init;
    }

    // Null: summary unavailable.
    // Empty collection: no upcoming trips.
    public IReadOnlyList<HomeUpcomingTripResponse>? UpcomingTrips
    {
        get;
        init;
    }
}
