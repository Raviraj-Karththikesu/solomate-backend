using System;
using System.ComponentModel.DataAnnotations;
using Solo_Mate_backend.DTOs.ConnectMe;

namespace Solo_Mate_backend.Services.ConnectMe.Validation;

public static class MessageForwardingValidator
{
    public static void ValidateForwardRequest(
        Guid currentUserId,
        Guid sourceMessageId,
        ForwardMessageRequestDto request)
    {
        ArgumentNullException.ThrowIfNull(request);

        ConnectMeValidator.ValidateId(
            currentUserId, nameof(currentUserId));

        ConnectMeValidator.ValidateId(
            sourceMessageId, nameof(sourceMessageId));

        ConnectMeValidator.ValidateId(
            request.TargetConnectionId,
            nameof(request.TargetConnectionId));

        ConnectMeValidator.ValidateId(
            request.ClientMessageId,
            nameof(request.ClientMessageId));
    }

    public static void ValidateSourceMessage(
        Guid currentUserId,
        Guid firstUserId,
        Guid secondUserId,
        bool isDeletedForEveryone,
        bool isHiddenForCurrentUser)
    {
        ChatAccessValidator.ValidateParticipant(
            currentUserId,
            firstUserId,
            secondUserId);

        ChatAccessValidator.ValidateMessageVisibility(
            isDeletedForEveryone,
            isHiddenForCurrentUser);
    }

    public static void ValidateTargetConnection(
        Guid currentUserId,
        Guid firstUserId,
        Guid secondUserId,
        bool isConnectionActive,
        bool isBlocked,
        bool isCurrentUserActive,
        bool isOtherUserActive)
    {
        ChatAccessValidator.ValidateMessagingAccess(
            currentUserId,
            firstUserId,
            secondUserId,
            isConnectionActive,
            isBlocked,
            isCurrentUserActive,
            isOtherUserActive);
    }
}