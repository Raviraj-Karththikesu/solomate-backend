using System;
using System.Threading;
using System.Threading.Tasks;

namespace Solo_Mate_backend.Interfaces.Repositories.ConnectMe;

public interface ITravelerDiscoveryRepository
{
    Task<bool> IsActiveTravelerAsync(
        Guid travelerId,
        CancellationToken cancellationToken = default);

    Task<bool> IsDiscoveryEnabledAsync(
        Guid travelerId,
        CancellationToken cancellationToken = default);

    Task<bool> HasBlockBetweenUsersAsync(
        Guid currentUserId,
        Guid travelerId,
        CancellationToken cancellationToken = default);

    Task<bool> IsTripOwnedByTravelerAsync(
        Guid tripId,
        Guid travelerId,
        CancellationToken cancellationToken = default);

    Task<bool> IsEmailVerifiedAsync(
        Guid travelerId,
        CancellationToken cancellationToken = default);
}