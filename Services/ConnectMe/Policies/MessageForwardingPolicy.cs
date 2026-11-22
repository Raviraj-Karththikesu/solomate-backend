using System;
using System.ComponentModel.DataAnnotations;
using System.Threading;
using System.Threading.Tasks;
using Solo_Mate_backend.Interfaces.Repositories.ConnectMe;

namespace Solo_Mate_backend.Services.ConnectMe.Policies;

public sealed class MessageForwardingPolicy
{
    private readonly IMessageRepository _repository;
    private readonly IConnectionRequestRepository _accountRepository;

    public MessageForwardingPolicy(
        IMessageRepository repository,
        IConnectionRequestRepository accountRepository)
    {
        _repository = repository
            ?? throw new ArgumentNullException(
                nameof(repository));

        _accountRepository = accountRepository
            ?? throw new ArgumentNullException(
                nameof(accountRepository));
    }

    public async Task ValidateForwardAccessAsync(
        Guid currentUserId,
        Guid sourceConnectionId,
        Guid sourceMessageId,
        Guid targetConnectionId,
        CancellationToken cancellationToken = default)
    {
        if (currentUserId == Guid.Empty ||
            sourceConnectionId == Guid.Empty ||
            sourceMessageId == Guid.Empty ||
            targetConnectionId == Guid.Empty)
        {
            throw new ValidationException(
                "Valid user, message and connection IDs are required.");
        }

        if (!await _accountRepository.IsActiveTravelerAsync(
            currentUserId,
            cancellationToken))
        {
            throw new UnauthorizedAccessException(
                "An active traveler account is required.");
        }

        if (!await _repository.IsConnectionParticipantAsync(
            sourceConnectionId,
            currentUserId,
            cancellationToken))
        {
            throw new UnauthorizedAccessException(
                "Source conversation access denied.");
        }

        if (!await _repository.IsMessageInConnectionAsync(
            sourceMessageId,
            sourceConnectionId,
            cancellationToken))
        {
            throw new ValidationException(
                "The source message is unavailable.");
        }

        if (!await _repository.IsMessageVisibleToUserAsync(
            sourceMessageId,
            currentUserId,
            cancellationToken))
        {
            throw new ValidationException(
                "The source message is unavailable.");
        }

        if (!await _repository.IsConnectionParticipantAsync(
            targetConnectionId,
            currentUserId,
            cancellationToken))
        {
            throw new UnauthorizedAccessException(
                "Target conversation access denied.");
        }

        if (await _repository.HasBlockInConnectionAsync(
            targetConnectionId,
            cancellationToken))
        {
            throw new UnauthorizedAccessException(
                "Forwarding is unavailable for this conversation.");
        }

        if (!await _repository.IsConnectionActiveAsync(
            targetConnectionId,
            cancellationToken))
        {
            throw new ValidationException(
                "An active target connection is required.");
        }
    }
}