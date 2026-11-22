using System;
using System.Threading;
using System.Threading.Tasks;

namespace Solo_Mate_backend.Interfaces.Repositories;

public enum TripLifecycleOperation
{
    Start = 1,
    Complete = 2,
    Cancel = 3,
    Delete = 4
}

public interface ITripLifecycleRepository
{
    Task<TripWriteResult> ExecuteAsync(
        Guid userId,
        Guid tripId,
        TripLifecycleOperation operation,
        byte[] expectedVersion,
        CancellationToken cancellationToken = default);
}