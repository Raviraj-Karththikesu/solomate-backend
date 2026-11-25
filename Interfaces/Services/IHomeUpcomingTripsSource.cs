using Solo_Mate_backend.DTOs.Home;

namespace Solo_Mate_backend.Interfaces.Services;

public interface IHomeUpcomingTripsSource
{
    // Null: upcoming-trip summary is unavailable.
    // Empty collection: no eligible upcoming trips.
    //
    // Trip eligibility, ordering, ownership filtering
    // and limits must be enforced by the approved
    // Trip Planning implementation.

    Task<IReadOnlyList<HomeUpcomingTripResponse>?>
        GetUpcomingTripsAsync(
            Guid ownerUserId,
            CancellationToken cancellationToken = default);
}
