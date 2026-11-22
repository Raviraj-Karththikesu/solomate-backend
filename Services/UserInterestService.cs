using System.ComponentModel.DataAnnotations;
using Solo_Mate_backend.DTOs.Profile;
using Solo_Mate_backend.Exceptions;
using Solo_Mate_backend.Helpers;
using Solo_Mate_backend.Interfaces.Repositories;
using Solo_Mate_backend.Interfaces.Services;

namespace Solo_Mate_backend.Services;

public sealed class UserInterestService
    : IUserInterestService
{
    private readonly IUserInterestRepository
        _repository;

    public UserInterestService(
        IUserInterestRepository repository)
    {
        ArgumentNullException.ThrowIfNull(repository);

        _repository = repository;
    }

    // GET OWN PERSISTED INTERESTS

    public async Task<IReadOnlyList<TravelInterestResponse>>
        GetInterestsAsync(
            Guid ownerUserId,
            CancellationToken cancellationToken = default)
    {
        ProfileServiceValidation.EnsureOwner(
            ownerUserId);

        var interests =
            await _repository.GetInterestsAsync(
                ownerUserId,
                cancellationToken);

        if (interests is null)
        {
            throw new NotFoundException(
                "Traveler account not found.");
        }

        // An empty collection is a valid result.

        return interests;
    }

    // ATOMIC REPLACEMENT OF OWN INTERESTS

    public async Task<IReadOnlyList<TravelInterestResponse>>
        UpdateInterestsAsync(
            Guid ownerUserId,
            UpdateTravelInterestsRequest request,
            CancellationToken cancellationToken = default)
    {
        ProfileServiceValidation.EnsureOwner(
            ownerUserId);

        ArgumentNullException.ThrowIfNull(request);

        // Reject missing collections, duplicate identifiers
        // and empty GUIDs before persistence.

        ProfileServiceValidation.EnsureValid(
            ProfileInputValidator.Validate(request));

        // Snapshot the validated collection.

        var interestIds =
            request.InterestIds.ToArray();

        // An empty collection intentionally clears
        // all existing interest selections.
        //
        // The repository validates current account eligibility
        // and active catalogue entries inside one transaction.

        var result =
            await _repository.ReplaceInterestsAsync(
                ownerUserId,
                interestIds,
                cancellationToken);

        return result.Status switch
        {
            UserInterestWriteStatus.Updated
                when result.Interests is not null
                    => result.Interests,

            UserInterestWriteStatus.IneligibleTraveler
                => throw new NotFoundException(
                    "Traveler account not found."),

            UserInterestWriteStatus.InvalidInterestSelection
                => throw new ValidationException(
                    "All selected interests must exist and be active, without duplicate or empty identifiers."),

            _ => throw new InvalidOperationException(
                "Unexpected travel interest replacement result.")
        };
    }
}
