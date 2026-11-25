using Solo_Mate_backend.DTOs.Home;
using Solo_Mate_backend.Interfaces.Services;

namespace Solo_Mate_backend.Services;

public sealed class HomeDashboardService
    : IHomeDashboardService
{
    private readonly IProfileService
        _profileService;

    private readonly IHomeUpcomingTripsSource
        _upcomingTripsSource;

    public HomeDashboardService(
        IProfileService profileService,
        IHomeUpcomingTripsSource upcomingTripsSource)
    {
        ArgumentNullException.ThrowIfNull(
            profileService);

        ArgumentNullException.ThrowIfNull(
            upcomingTripsSource);

        _profileService = profileService;

        _upcomingTripsSource = upcomingTripsSource;
    }

    public async Task<HomeDashboardResponse>
        GetDashboardAsync(
            Guid ownerUserId,
            CancellationToken cancellationToken = default)
    {
        ProfileServiceValidation.EnsureOwner(
            ownerUserId);

        cancellationToken.ThrowIfCancellationRequested();

        // Existing identity service checks the current
        // active Traveler account through its repository.
        //
        // A full Profile record is not required for
        // retrieving Home Dashboard identity.

        var identity =
            await _profileService.GetIdentityAsync(
                ownerUserId,
                cancellationToken);

        if (identity.UserId != ownerUserId)
        {
            throw new InvalidOperationException(
                "Unexpected traveler identity result.");
        }

        // Delegate upcoming trips to the integration source.
        // Never duplicate Trip Planning eligibility logic.

        var upcomingTrips =
            await _upcomingTripsSource
                .GetUpcomingTripsAsync(
                    ownerUserId,
                    cancellationToken);

        return new HomeDashboardResponse
        {
            Traveler = new HomeTravelerResponse
            {
                UserId = identity.UserId,

                FullName = identity.FullName,

                // Protected media delivery is deferred.
                PhotoUrl = null
            },

            // Preserve null and empty-list semantics.
            UpcomingTrips = upcomingTrips
        };
    }
}
