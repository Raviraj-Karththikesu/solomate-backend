using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.Interfaces.Repositories;
using Solo_Mate_backend.Interfaces.Services;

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
            return null;
        }

        return new PublicRouteWaypoint(
            (double)location.Latitude,
            (double)location.Longitude);
    }
}