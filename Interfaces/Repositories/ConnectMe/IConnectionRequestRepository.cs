using System;
using System.Threading;
using System.Threading.Tasks;

namespace Solo_Mate_backend.Interfaces.Repositories.ConnectMe;

public interface IConnectionRequestRepository
{
    Task<bool> HasPendingRequestAsync(
        Guid firstUserId,
        Guid secondUserId,
        CancellationToken cancellationToken = default);

    Task<bool> HasActiveConnectionAsync(
        Guid firstUserId,
        Guid secondUserId,
        CancellationToken cancellationToken = default);

    Task<bool> HasBlockBetweenUsersAsync(
        Guid firstUserId,
        Guid secondUserId,
        CancellationToken cancellationToken = default);

    Task<bool> IsActiveTravelerAsync(
        Guid userId,
        CancellationToken cancellationToken = default);
}