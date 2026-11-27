using Solo_Mate_backend.DTOs.Home;
using Solo_Mate_backend.Interfaces.Services;

namespace Solo_Mate_backend.Services.TripPlanning;

/// <summary>
/// Adapts the approved Trip Planning upcoming-trip summary to the existing
/// Home contract. Eligibility and authorization remain enforced by ITripService.
/// </summary>
public sealed class HomeUpcomingTripsSourceAdapter : IHomeUpcomingTripsSource
{
    private readonly ITripService _tripService;

    public HomeUpcomingTripsSourceAdapter(ITripService tripService)
    {
        ArgumentNullException.ThrowIfNull(tripService);
        _tripService = tripService;
    }

    public async Task<IReadOnlyList<HomeUpcomingTripResponse>?> GetUpcomingTripsAsync(
        Guid ownerUserId,
        CancellationToken cancellationToken = default)
    {
        // ITripService owns traveler validation, active-account/restriction
        // enforcement and Sri Lanka local-date filtering. Do not swallow errors.
        var summaries = await _tripService.GetUpcomingTripsAsync(
            ownerUserId,
            cancellationToken);

        ArgumentNullException.ThrowIfNull(summaries);

        return summaries
            .Select(summary => new HomeUpcomingTripResponse
            {
                TripId = summary.TripId,
                TripName = summary.Title,
                StartDate = summary.StartDate,
                EndDate = summary.EndDate
            })
            .ToArray();
    }
}
