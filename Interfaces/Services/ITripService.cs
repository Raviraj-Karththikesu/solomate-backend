using System;
using System.Threading;
using System.Threading.Tasks;
using Solo_Mate_backend.DTOs.TripPlanning;
using Solo_Mate_backend.Interfaces.Repositories;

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

    Task<TripWriteResult> CreateTripAsync(
        Guid userId,
        CreateTripRequest request,
        CancellationToken cancellationToken = default);

    Task<TripWriteResult> UpdateTripAsync(
        Guid userId,
        Guid tripId,
        UpdateTripRequest request,
        CancellationToken cancellationToken = default);

    // Review-only proposal: Home contract approval is still pending.
    Task<IReadOnlyList<UpcomingTripSummaryDto>> GetUpcomingTripsAsync(
        Guid userId,
        CancellationToken cancellationToken = default);
}
