namespace Solo_Mate_backend.DTOs.TripPlanning;

public sealed class UpcomingTripSummaryDto
{
    public Guid TripId { get; init; }
    public string Title { get; init; } = string.Empty;
    public Guid DistrictId { get; init; }
    public string DistrictName { get; init; } = string.Empty;
    public DateOnly StartDate { get; init; }
    public DateOnly EndDate { get; init; }
    public string Status { get; init; } = string.Empty;
}
