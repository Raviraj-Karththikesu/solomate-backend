using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.Interfaces.Repositories;
using Solo_Mate_backend.Interfaces.Services;
using Solo_Mate_backend.Services.TripPlanning;

namespace Solo_Mate_backend.Repositories;

public sealed class PublicRouteLocationRepository
    : IPublicRouteLocationRepository
{
    private readonly AppDbContext _context;

    public PublicRouteLocationRepository(
        AppDbContext context)
    {
        _context = context;
    }

    public async Task<PublicRouteWaypoint?>
        FindPublicWaypointAsync(
            decimal latitude,
            decimal longitude,
            CancellationToken cancellationToken = default)
    {
        var location = await _context.Locations
            .AsNoTracking()
            .Where(l =>
                l.IsActive &&
                l.Latitude == latitude &&
                l.Longitude == longitude &&
                _context.Districts.Any(d =>
                    d.DistrictId == l.DistrictId &&
                    d.IsActive))
            .OrderBy(l => l.LocationId)
            .FirstOrDefaultAsync(cancellationToken);

        if (location is null)
        {
            // The app's own town list, when the catalogue has no row for it.
            return PublicTownPoints.Contains(latitude, longitude)
                ? new PublicRouteWaypoint((double)latitude, (double)longitude)
                : null;
        }

        return new PublicRouteWaypoint(
            (double)location.Latitude,
            (double)location.Longitude);
    }
}