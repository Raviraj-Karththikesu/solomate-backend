using System;
using System.ComponentModel.DataAnnotations;
using System.Threading;
using System.Threading.Tasks;
using Solo_Mate_backend.DTOs.TripPlanning;
using Solo_Mate_backend.Interfaces.Repositories;
using Solo_Mate_backend.Interfaces.Services;

namespace Solo_Mate_backend.Services;

public sealed class TripService : ITripService
{
    private readonly ITripRepository _tripRepository;

    public TripService(ITripRepository tripRepository)
    {
        _tripRepository = tripRepository;
    }

    public Task<PagedResultDto<TripListItemDto>>
        GetMyTripsAsync(
            Guid userId,
            TripListQuery query,
            CancellationToken cancellationToken = default)
    {
        ValidateUserId(userId);

        ArgumentNullException.ThrowIfNull(query);

        Validator.ValidateObject(
            query,
            new ValidationContext(query),
            validateAllProperties: true);

        return _tripRepository.GetByUserIdAsync(
            userId,
            query,
            cancellationToken);
    }

    public Task<TripDetailsDto?> GetTripDetailsAsync(
        Guid userId,
        Guid tripId,
        CancellationToken cancellationToken = default)
    {
        ValidateUserId(userId);

        if (tripId == Guid.Empty)
        {
            throw new ValidationException(
                "TripId must not be empty.");
        }

        return _tripRepository.GetByIdAsync(
            tripId,
            userId,
            cancellationToken);
    }

    private static void ValidateUserId(Guid userId)
    {
        if (userId == Guid.Empty)
        {
            throw new ValidationException(
                "A valid user identifier is required.");
        }
    }
}
