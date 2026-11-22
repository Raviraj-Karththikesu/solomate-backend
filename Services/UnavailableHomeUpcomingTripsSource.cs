using Solo_Mate_backend.DTOs.Home;
using Solo_Mate_backend.Interfaces.Services;

namespace Solo_Mate_backend.Services;

public sealed class UnavailableHomeUpcomingTripsSource
    : IHomeUpcomingTripsSource
{
    public Task<IReadOnlyList<HomeUpcomingTripResponse>?>
        GetUpcomingTripsAsync(
            Guid ownerUserId,
            CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        ProfileServiceValidation.EnsureOwner(
            ownerUserId);

        // Do not fabricate an empty trip collection.
        // The approved Trip Planning summary is not
        // integrated yet.

        return Task.FromResult<
            IReadOnlyList<HomeUpcomingTripResponse>?
        >(null);
    }
}
