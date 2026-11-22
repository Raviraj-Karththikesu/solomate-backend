using System;
using System.ComponentModel.DataAnnotations;
using System.Threading;
using System.Threading.Tasks;
using Solo_Mate_backend.Interfaces.Repositories.ConnectMe;
using Solo_Mate_backend.Services.ConnectMe.Validation;

namespace Solo_Mate_backend.Services.ConnectMe.Policies;

public sealed class ConnectionRequestPolicy
{
    private readonly IConnectionRequestRepository _repository;

    public ConnectionRequestPolicy(
        IConnectionRequestRepository repository)
    {
        _repository = repository
            ?? throw new ArgumentNullException(nameof(repository));
    }

    public async Task ValidateSendRequestAsync(
        Guid senderId,
        Guid recipientId,
        CancellationToken cancellationToken = default)
    {
        ConnectionRequestValidator.ValidateSendRequest(
            senderId, recipientId);

        if (!await _repository.IsActiveTravelerAsync(
            senderId, cancellationToken))
        {
            throw new UnauthorizedAccessException(
                "An active traveler account is required.");
        }

        if (!await _repository.IsActiveTravelerAsync(
            recipientId, cancellationToken))
        {
            throw new ValidationException(
                "This traveler is unavailable.");
        }

        if (await _repository.HasBlockBetweenUsersAsync(
            senderId, recipientId, cancellationToken))
        {
            throw new ValidationException(
                "This traveler is unavailable.");
        }

        if (await _repository.HasActiveConnectionAsync(
            senderId, recipientId, cancellationToken))
        {
            throw new ValidationException(
                "You are already connected.");
        }

        if (await _repository.HasPendingRequestAsync(
            senderId, recipientId, cancellationToken))
        {
            throw new ValidationException(
                "A connection request is already pending.");
        }
    }
}