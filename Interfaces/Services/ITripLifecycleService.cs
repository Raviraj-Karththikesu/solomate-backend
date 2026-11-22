using System;
using System.Threading;
using System.Threading.Tasks;
using Solo_Mate_backend.DTOs.TripPlanning;
using Solo_Mate_backend.Interfaces.Repositories;

namespace Solo_Mate_backend.Interfaces.Services;

public interface ITripLifecycleService
{
    Task<TripWriteResult> ExecuteAsync(
        Guid userId,
        Guid tripId,
        TripLifecycleOperation operation,
        TripLifecycleRequest request,
        CancellationToken cancellationToken = default);
}