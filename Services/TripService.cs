using System.ComponentModel.DataAnnotations;
using Solo_Mate_backend.DTOs.TripPlanning;
using Solo_Mate_backend.Interfaces.Repositories;
using Solo_Mate_backend.Interfaces.Services;

namespace Solo_Mate_backend.Services;

public sealed class TripService : ITripService
{
    private readonly ITripRepository _tripRepository;

    private static readonly string[] AllowedStatuses =
    {
        "Draft",
        "Saved",
        "InProgress",
        "Completed",
        "Cancelled"
    };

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

        string? status = NormalizeStatus(query.Status);

        var normalizedQuery = new TripListQuery
        {
            Status = status,

            Page = query.Page,

            PageSize = query.PageSize
        };

        return _tripRepository.GetByUserIdAsync(
            userId,
            normalizedQuery,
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

    private static string? NormalizeStatus(
        string? status)
    {
        if (string.IsNullOrWhiteSpace(status))
        {
            return null;
        }

        string? matchedStatus =
            AllowedStatuses.FirstOrDefault(s =>
                string.Equals(
                    s,
                    status.Trim(),
                    StringComparison.OrdinalIgnoreCase));

        if (matchedStatus is null)
        {
            throw new ValidationException(
                "Invalid trip status.");
        }

        return matchedStatus;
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