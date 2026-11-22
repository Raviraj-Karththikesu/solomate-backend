using System;
using System.Threading;
using System.Threading.Tasks;

namespace Solo_Mate_backend.Interfaces.Repositories.ConnectMe;

public interface ITravelerReviewRepository
{
    Task<bool> TravelerExistsAsync(
        Guid travelerId,
        CancellationToken cancellationToken = default);

    Task<bool> TripExistsAsync(
        Guid tripId,
        CancellationToken cancellationToken = default);

    Task<bool> IsTripCompletedAsync(
        Guid tripId,
        CancellationToken cancellationToken = default);

    Task<bool> IsEligibleTravelCompanionAsync(
        Guid tripId,
        Guid reviewerId,
        Guid revieweeId,
        CancellationToken cancellationToken = default);

    Task<bool> HasExistingReviewAsync(
        Guid tripId,
        Guid reviewerId,
        Guid revieweeId,
        CancellationToken cancellationToken = default);
}