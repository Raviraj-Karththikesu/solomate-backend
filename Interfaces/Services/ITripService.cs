using System;
using System.Threading;
using System.Threading.Tasks;
using Solo_Mate_backend.DTOs.TripPlanning;

namespace Solo_Mate_backend.Interfaces.Services;

public interface ITripService
{
    Task<PagedResultDto<TripListItemDto>>
        GetMyTripsAsync(
            Guid userId,
            TripListQuery query,
            CancellationToken cancellationToken = default);

    Task<TripDetailsDto?> GetTripDetailsAsync(
        Guid userId,
        Guid tripId,
        CancellationToken cancellationToken = default);
}
