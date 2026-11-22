using System;
using System.ComponentModel.DataAnnotations;
using System.Threading;
using System.Threading.Tasks;
using Solo_Mate_backend.Interfaces.Repositories.ConnectMe;

namespace Solo_Mate_backend.Services.ConnectMe.Policies;

public sealed class MessageMutationPolicy
{
    private readonly IMessageRepository _repository;
    private readonly IConnectionRequestRepository _accountRepository;

    public MessageMutationPolicy(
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

    public async Task ValidateMessageAccessAsync(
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
            throw new UnauthorizedAccessException(
                "Message access denied.");
        }

        if (!await _repository.IsMessageVisibleToUserAsync(
            messageId,
            currentUserId,
            cancellationToken))
        {
            throw new ValidationException(
                "The message is unavailable.");
        }
    }

    public async Task ValidateDeleteForMeAsync(
        Guid currentUserId,
        Guid connectionId,
        Guid messageId,
        CancellationToken cancellationToken = default)
    {
        await ValidateMessageAccessAsync(
            currentUserId,
            connectionId,
            messageId,
            cancellationToken);
    }

    public async Task ValidateSenderOwnershipAsync(
        Guid currentUserId,
        Guid connectionId,
        Guid messageId,
        CancellationToken cancellationToken = default)
    {
        await ValidateMessageAccessAsync(
            currentUserId,
            connectionId,
            messageId,
            cancellationToken);

        if (!await _repository.IsMessageOwnerAsync(
            messageId,
            currentUserId,
            cancellationToken))
        {
            throw new UnauthorizedAccessException(
                "Only the message sender can perform this operation.");
        }
    }

    public async Task ValidateEditAccessAsync(
        Guid currentUserId,
        Guid connectionId,
        Guid messageId,
        CancellationToken cancellationToken = default)
    {
        await ValidateSenderOwnershipAsync(
            currentUserId,
            connectionId,
            messageId,
            cancellationToken);

        if (await _repository.HasBlockInConnectionAsync(
            connectionId,
            cancellationToken))
        {
            throw new UnauthorizedAccessException(
                "Message editing is unavailable.");
        }

        if (!await _repository.IsConnectionActiveAsync(
            connectionId,
            cancellationToken))
        {
            throw new ValidationException(
                "An active connection is required.");
        }
    }

    public async Task ValidateDeleteForEveryoneAsync(
        Guid currentUserId,
        Guid connectionId,
        Guid messageId,
        CancellationToken cancellationToken = default)
    {
        await ValidateSenderOwnershipAsync(
            currentUserId,
            connectionId,
            messageId,
            cancellationToken);
    }

    public static void ValidateExpectedVersion(
        byte[] expectedVersion)
    {
        if (expectedVersion is null ||
            expectedVersion.Length != 8)
        {
            throw new ValidationException(
                "A valid eight-byte version is required.");
        }
    }
}