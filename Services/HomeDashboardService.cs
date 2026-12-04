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

    private readonly Interfaces.Repositories.IMediaRepository? _media;

    public HomeDashboardService(
        IProfileService profileService,
        IHomeUpcomingTripsSource upcomingTripsSource,
        Interfaces.Repositories.IMediaRepository? media = null)
    {
        _media = media;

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

        string? photoKey = null;
        if (_media is not null)
        {
            (_, photoKey) = await _media.GetProfilePhotoKeyAsync(ownerUserId, cancellationToken);
        }

        return new HomeDashboardResponse
        {
            Traveler = new HomeTravelerResponse
            {
                UserId = identity.UserId,

                FullName = identity.FullName,

                // Served by the protected profile photo endpoint.
                PhotoUrl = photoKey is null
                    ? null
                    : Media.MediaService.ProfilePhotoUrl(identity.UserId, photoKey)
            },

            // Preserve null and empty-list semantics.
            UpcomingTrips = upcomingTrips
        };
    }
}
