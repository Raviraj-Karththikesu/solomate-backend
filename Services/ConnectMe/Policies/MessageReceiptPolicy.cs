using System;
using System.ComponentModel.DataAnnotations;
using System.Threading;
using System.Threading.Tasks;
using Solo_Mate_backend.Interfaces.Repositories.ConnectMe;

namespace Solo_Mate_backend.Services.ConnectMe.Policies;

public sealed class MessageReceiptPolicy
{
    private readonly IMessageRepository _repository;
    private readonly IConnectionRequestRepository _accountRepository;

    public MessageReceiptPolicy(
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

    public async Task ValidateReceiptAccessAsync(
        Guid currentUserId,
        Guid connectionId,
        Guid messageId,
        CancellationToken cancellationToken = default)
    {
        if (currentUserId == Guid.Empty ||
            connectionId == Guid.Empty ||
            messageId == Guid.Empty)
        {
            throw new ValidationException(
                "Valid user, connection and message IDs are required.");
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

        if (!await _repository.IsMessageInConnectionAsync(
            messageId,
            connectionId,
            cancellationToken))
        {
            throw new ValidationException(
                "The message is unavailable.");
        }

        if (!await _repository.IsMessageVisibleToUserAsync(
            messageId,
            currentUserId,
            cancellationToken))
        {
            throw new ValidationException(
                "The message is unavailable.");
        }

        if (await _repository.IsMessageOwnerAsync(
            messageId,
            currentUserId,
            cancellationToken))
        {
            throw new ValidationException(
                "You cannot update receipts for your own messages.");
        }

        if (await _repository.HasBlockInConnectionAsync(
            connectionId,
            cancellationToken))
        {
            throw new UnauthorizedAccessException(
                "Receipt updates are unavailable.");
        }

        if (!await _repository.IsConnectionActiveAsync(
            connectionId,
            cancellationToken))
        {
            throw new ValidationException(
                "An active connection is required.");
        }
    }
}