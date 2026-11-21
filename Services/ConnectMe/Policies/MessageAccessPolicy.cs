using System;
using System.ComponentModel.DataAnnotations;
using System.Threading;
using System.Threading.Tasks;
using Solo_Mate_backend.DTOs.ConnectMe;
using Solo_Mate_backend.Interfaces.Repositories.ConnectMe;
using Solo_Mate_backend.Services.ConnectMe.Validation;

namespace Solo_Mate_backend.Services.ConnectMe.Policies;

public sealed class MessageAccessPolicy
{
    private readonly IMessageRepository _repository;

    public MessageAccessPolicy(
        IMessageRepository repository)
    {
        _repository = repository
            ?? throw new ArgumentNullException(nameof(repository));
    }

    public async Task ValidateSendAccessAsync(
        Guid currentUserId,
        SendMessageRequestDto request,
        CancellationToken cancellationToken = default)
    {
        MessagePayloadValidator.ValidateSendMessage(
            currentUserId, request);

        Guid connectionId = request.ConnectionId!.Value;

        if (!await _repository.IsConnectionParticipantAsync(
            connectionId,
            currentUserId,
            cancellationToken))
        {
            throw new UnauthorizedAccessException(
                "You do not have access to this conversation.");
        }

        if (await _repository.HasBlockInConnectionAsync(
            connectionId,
            cancellationToken))
        {
            throw new UnauthorizedAccessException(
                "Messaging is unavailable for this conversation.");
        }

        if (!await _repository.IsConnectionActiveAsync(
            connectionId,
            cancellationToken))
        {
            throw new ValidationException(
                "An active connection is required.");
        }

        if (request.ReplyToMessageId.HasValue)
        {
            Guid replyId = request.ReplyToMessageId.Value;

            bool belongsToConnection =
                await _repository.IsMessageInConnectionAsync(
                    replyId,
                    connectionId,
                    cancellationToken);

            bool isVisible = belongsToConnection &&
                await _repository.IsMessageVisibleToUserAsync(
                    replyId,
                    currentUserId,
                    cancellationToken);

            if (!isVisible)
            {
                throw new ValidationException(
                    "The reply message is unavailable.");
            }
        }
    }
}