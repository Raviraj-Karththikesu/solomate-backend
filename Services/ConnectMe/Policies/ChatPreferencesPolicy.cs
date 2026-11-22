using System;
using System.ComponentModel.DataAnnotations;
using System.Threading;
using System.Threading.Tasks;
using Solo_Mate_backend.Interfaces.Repositories.ConnectMe;

namespace Solo_Mate_backend.Services.ConnectMe.Policies;

public sealed class ChatPreferencesPolicy
{
    private readonly IChatPreferencesRepository _repository;
    private readonly IConnectionRequestRepository _accountRepository;

    public ChatPreferencesPolicy(
        IChatPreferencesRepository repository,
        IConnectionRequestRepository accountRepository)
    {
        _repository = repository
            ?? throw new ArgumentNullException(
                nameof(repository));

        _accountRepository = accountRepository
            ?? throw new ArgumentNullException(
                nameof(accountRepository));
    }

    public async Task ValidateAccessAsync(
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
                "Conversation access denied.");
        }
    }

    public async Task<bool> IsCurrentVersionAsync(
        Guid currentUserId,
        Guid connectionId,
        byte[] expectedVersion,
        CancellationToken cancellationToken = default)
    {
        await ValidateAccessAsync(
            currentUserId,
            connectionId,
            cancellationToken);

        if (expectedVersion is null ||
            expectedVersion.Length != 8)
        {
            throw new ValidationException(
                "A valid eight-byte version is required.");
        }

        byte[]? currentVersion =
            await _repository.GetPreferenceVersionAsync(
                connectionId,
                currentUserId,
                cancellationToken);

        return currentVersion is not null &&
               currentVersion.Length == 8 &&
               currentVersion.AsSpan()
                   .SequenceEqual(expectedVersion);
    }
}