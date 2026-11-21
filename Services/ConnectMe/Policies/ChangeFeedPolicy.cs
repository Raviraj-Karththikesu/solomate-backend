using System;
using System.ComponentModel.DataAnnotations;
using System.Threading;
using System.Threading.Tasks;
using Solo_Mate_backend.Interfaces.Repositories.ConnectMe;

namespace Solo_Mate_backend.Services.ConnectMe.Policies;

public sealed class ChangeFeedPolicy
{
    private readonly IChangeFeedRepository _repository;
    private readonly IConnectionRequestRepository _accountRepository;

    public ChangeFeedPolicy(
        IChangeFeedRepository repository,
        IConnectionRequestRepository accountRepository)
    {
        _repository = repository
            ?? throw new ArgumentNullException(
                nameof(repository));

        _accountRepository = accountRepository
            ?? throw new ArgumentNullException(
                nameof(accountRepository));
    }

    public async Task ValidateSynchronizationAccessAsync(
        Guid currentUserId,
        Guid connectionId,
        CancellationToken cancellationToken = default)
    {
        if (currentUserId == Guid.Empty ||
            connectionId == Guid.Empty)
        {
            throw new ValidationException(
                "Valid user and connection IDs are required.");
        }

        if (!await _accountRepository.IsActiveTravelerAsync(
            currentUserId,
            cancellationToken))
        {
            throw new UnauthorizedAccessException(
                "An active traveler account is required.");
        }

        if (!await _repository.IsConnectionParticipantAsync(
            connectionId,
            currentUserId,
            cancellationToken))
        {
            throw new UnauthorizedAccessException(
                "Conversation synchronization access denied.");
        }
    }
}