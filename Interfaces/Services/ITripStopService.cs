using System;
using System.Threading;
using System.Threading.Tasks;
using Solo_Mate_backend.DTOs.TripPlanning;
using Solo_Mate_backend.Interfaces.Repositories;

namespace Solo_Mate_backend.Interfaces.Services;

public interface ITripStopService
{
    Task<TripWriteResult> AddStopAsync(
        Guid userId,
        Guid tripId,
        AddTripStopRequest request,
        CancellationToken cancellationToken = default);

    Task<TripWriteResult> RemoveStopAsync(
        Guid userId,
        Guid tripId,
        RemoveTripStopRequest request,
        CancellationToken cancellationToken = default);

    Task<TripWriteResult> ReorderStopsAsync(
        Guid userId,
        Guid tripId,
        ReorderTripStopsRequest request,
        CancellationToken cancellationToken = default);
}
