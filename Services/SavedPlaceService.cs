using System.ComponentModel.DataAnnotations;
using Solo_Mate_backend.DTOs.Profile;
using Solo_Mate_backend.Exceptions;
using Solo_Mate_backend.Interfaces.Repositories;
using Solo_Mate_backend.Interfaces.Services;

namespace Solo_Mate_backend.Services;

public sealed class SavedPlaceService
    : ISavedPlaceService
{
    private readonly ISavedPlaceRepository
        _repository;

    public SavedPlaceService(
        ISavedPlaceRepository repository)
    {
        ArgumentNullException.ThrowIfNull(repository);

        _repository = repository;
    }

    // GET OWN SAVED PLACES

    public async Task<IReadOnlyList<SavedPlaceResponse>>
        GetAllAsync(
            Guid ownerUserId,
            CancellationToken cancellationToken = default)
    {
        ProfileServiceValidation.EnsureOwner(
            ownerUserId);

        var places = await _repository.GetAllAsync(
            ownerUserId,
            cancellationToken);

        if (places is null)
        {
            throw new NotFoundException(
                "Traveler account not found.");
        }

        // An empty list is a valid response.

        return places;
    }

    // SAVE AN ATTRACTION

    public async Task<SavedPlaceResponse> SaveAsync(
        Guid ownerUserId,
        Guid attractionId,
        CancellationToken cancellationToken = default)
    {
        ProfileServiceValidation.EnsureOwner(
            ownerUserId);

        ProfileServiceValidation.EnsureResourceId(
            attractionId,
            nameof(attractionId));

        var result = await _repository.SaveAsync(
            ownerUserId,
            attractionId,
            cancellationToken);

        return result.Status switch
        {
            SavedPlaceWriteStatus.Saved
                when result.Place is not null
                    => result.Place,

            // Repeated saves return the existing saved place
            // without creating duplicate records.

            SavedPlaceWriteStatus.AlreadySaved
                when result.Place is not null
                    => result.Place,

            SavedPlaceWriteStatus.IneligibleTraveler
                => throw new NotFoundException(
                    "Traveler account not found."),

            SavedPlaceWriteStatus.IneligibleAttraction
                => throw new ValidationException(
                    "The selected attraction does not exist or is inactive."),

            _ => throw new InvalidOperationException(
                "Unexpected saved-place creation result.")
        };
    }

    // REMOVE OWN SAVED PLACE

    public async Task RemoveAsync(
        Guid ownerUserId,
        Guid attractionId,
        CancellationToken cancellationToken = default)
    {
        ProfileServiceValidation.EnsureOwner(
            ownerUserId);

        ProfileServiceValidation.EnsureResourceId(
            attractionId,
            nameof(attractionId));

        var result = await _repository.RemoveAsync(
            ownerUserId,
            attractionId,
            cancellationToken);

        switch (result.Status)
        {
            case SavedPlaceWriteStatus.Removed:
                return;

            case SavedPlaceWriteStatus.NotFound:
                throw new NotFoundException(
                    "Saved place not found.");

            case SavedPlaceWriteStatus.IneligibleTraveler:
                throw new NotFoundException(
                    "Traveler account not found.");

            default:
                throw new InvalidOperationException(
                    "Unexpected saved-place removal result.");
        }
    }
}
