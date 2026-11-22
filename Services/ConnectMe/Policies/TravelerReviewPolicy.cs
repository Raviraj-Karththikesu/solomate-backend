using System;
using System.ComponentModel.DataAnnotations;
using System.Threading;
using System.Threading.Tasks;
using Solo_Mate_backend.Interfaces.Repositories.ConnectMe;

namespace Solo_Mate_backend.Services.ConnectMe.Policies;

public sealed class TravelerReviewPolicy
{
    private readonly ITravelerReviewRepository _repository;
    private readonly IConnectionRequestRepository _accountRepository;

    public TravelerReviewPolicy(
        ITravelerReviewRepository repository,
        IConnectionRequestRepository accountRepository)
    {
        _repository = repository
            ?? throw new ArgumentNullException(
                nameof(repository));

        _accountRepository = accountRepository
            ?? throw new ArgumentNullException(
                nameof(accountRepository));
    }

    public async Task ValidateReviewEligibilityAsync(
        Guid reviewerId,
        Guid revieweeId,
        Guid tripId,
        CancellationToken cancellationToken = default)
    {
        if (reviewerId == Guid.Empty ||
            revieweeId == Guid.Empty ||
            tripId == Guid.Empty)
        {
            throw new ValidationException(
                "Valid traveler and trip IDs are required.");
        }

        if (reviewerId == revieweeId)
        {
            throw new ValidationException(
                "You cannot review your own account.");
        }

        if (!await _accountRepository.IsActiveTravelerAsync(
            reviewerId,
            cancellationToken))
        {
            throw new UnauthorizedAccessException(
                "An active traveler account is required.");
        }

        if (!await _repository.TravelerExistsAsync(
            revieweeId,
            cancellationToken))
        {
            throw new ValidationException(
                "The selected traveler is unavailable.");
        }

        if (!await _repository.IsEligibleTravelCompanionAsync(
            tripId,
            reviewerId,
            revieweeId,
            cancellationToken))
        {
            throw new UnauthorizedAccessException(
                "You are not eligible to review this traveler.");
        }

        if (!await _repository.IsTripCompletedAsync(
            tripId,
            cancellationToken))
        {
            throw new ValidationException(
                "Reviews are available after trip completion.");
        }

        if (await _repository.HasExistingReviewAsync(
            tripId,
            reviewerId,
            revieweeId,
            cancellationToken))
        {
            throw new ValidationException(
                "You have already submitted a review for this traveler.");
        }
    }
}