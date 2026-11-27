using System;
using System.Threading;
using System.Threading.Tasks;
using Solo_Mate_backend.DTOs.TripPlanning;

namespace Solo_Mate_backend.Interfaces.Repositories;

public interface ITripRepository
{
    Task<PagedResultDto<TripListItemDto>>
        GetByUserIdAsync(
            Guid userId,
            TripListQuery query,
            CancellationToken cancellationToken = default);

    Task<TripDetailsDto?> GetByIdAsync(
        Guid tripId,
        Guid userId,
        CancellationToken cancellationToken = default);

    // Review-only proposal: preserve all existing members.
    Task<IReadOnlyList<UpcomingTripSummaryDto>> GetUpcomingTripsAsync(
        Guid userId,
        DateOnly sriLankaToday,
        CancellationToken cancellationToken = default);
}
