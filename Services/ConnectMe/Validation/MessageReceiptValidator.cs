using System;
using System.ComponentModel.DataAnnotations;
using Solo_Mate_backend.DTOs.ConnectMe;

namespace Solo_Mate_backend.Services.ConnectMe.Validation;

public static class MessageReceiptValidator
{
    public static void ValidateDelivered(
        Guid currentUserId,
        MessageReceiptRequestDto request)
    {
        ArgumentNullException.ThrowIfNull(request);

        ConnectMeValidator.ValidateId(
            currentUserId, nameof(currentUserId));

        ConnectMeValidator.ValidateId(
            request.MessageId,
            nameof(request.MessageId));
    }

    public static void ValidateRead(
        Guid currentUserId,
        MarkMessagesReadRequestDto request)
    {
        ArgumentNullException.ThrowIfNull(request);

        ConnectMeValidator.ValidateId(
            currentUserId, nameof(currentUserId));

        ConnectMeValidator.ValidateId(
            request.ConnectionId,
            nameof(request.ConnectionId));

        if (!request.ThroughSequence.HasValue ||
            request.ThroughSequence.Value <= 0)
        {
            throw new ValidationException(
                "A valid message sequence is required.");
        }
    }

    public static void ValidateReceiptOwnership(
        Guid currentUserId,
        Guid senderId,
        Guid recipientId)
    {
        ConnectMeValidator.ValidateDifferentUsers(
            senderId, recipientId);

        ConnectMeValidator.ValidateId(
            currentUserId, nameof(currentUserId));

        if (currentUserId != recipientId)
        {
            throw new UnauthorizedAccessException(
                "Only the recipient can acknowledge this message.");
        }
    }
}