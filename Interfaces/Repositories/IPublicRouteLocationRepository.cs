using System.Threading;
using System.Threading.Tasks;
using Solo_Mate_backend.Interfaces.Services;

namespace Solo_Mate_backend.Interfaces.Repositories;

public interface IPublicRouteLocationRepository
{
    Task<PublicRouteWaypoint?> FindPublicWaypointAsync(
        decimal latitude,
        decimal longitude,
        CancellationToken cancellationToken = default);
}