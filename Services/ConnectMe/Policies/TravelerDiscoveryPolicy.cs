using System;
using System.ComponentModel.DataAnnotations;
using System.Threading;
using System.Threading.Tasks;
using Solo_Mate_backend.Interfaces.Repositories.ConnectMe;

namespace Solo_Mate_backend.Services.ConnectMe.Policies;

public sealed class TravelerDiscoveryPolicy
{
    private readonly ITravelerDiscoveryRepository _repository;

    public TravelerDiscoveryPolicy(
        ITravelerDiscoveryRepository repository)
    {
        _repository = repository
            ?? throw new ArgumentNullException(
                nameof(repository));
    }

    public async Task<bool> CanDiscoverTravelerAsync(
        Guid currentUserId,
        Guid travelerId,
        CancellationToken cancellationToken = default)
    {
        if (currentUserId == Guid.Empty)
        {
            throw new ValidationException(
                "Current user ID is required.");
        }

        if (travelerId == Guid.Empty)
        {
            return false;
        }

        if (currentUserId == travelerId)
        {
            return false;
        }

        if (!await _repository.IsActiveTravelerAsync(
            currentUserId, cancellationToken))
        {
            return false;
        }

        if (!await _repository.IsActiveTravelerAsync(
            travelerId, cancellationToken))
        {
            return false;
        }

        if (!await _repository.IsDiscoveryEnabledAsync(
            travelerId, cancellationToken))
        {
            return false;
        }

        if (await _repository.HasBlockBetweenUsersAsync(
            currentUserId,
            travelerId,
            cancellationToken))
        {
            return false;
        }

        return true;
    }

    public async Task ValidateTripOwnershipAsync(
        Guid currentUserId,
        Guid tripId,
        CancellationToken cancellationToken = default)
    {
        if (currentUserId == Guid.Empty ||
            tripId == Guid.Empty)
        {
            throw new ValidationException(
                "Valid user and trip IDs are required.");
        }

        if (!await _repository.IsActiveTravelerAsync(
            currentUserId, cancellationToken))
        {
            throw new UnauthorizedAccessException(
                "An active traveler account is required.");
        }

        if (!await _repository.IsTripOwnedByTravelerAsync(
            tripId,
            currentUserId,
            cancellationToken))
        {
            throw new UnauthorizedAccessException(
                "Trip access denied.");
        }
    }
}