using System;
using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.Services.ConnectMe.Validation;

public static class ChatAccessValidator
{
    public static void ValidateParticipant(
        Guid currentUserId,
        Guid firstUserId,
        Guid secondUserId)
    {
        ConnectMeValidator.ValidateId(
            currentUserId, nameof(currentUserId));

        if (currentUserId != firstUserId &&
            currentUserId != secondUserId)
        {
            throw new UnauthorizedAccessException(
                "You do not have access to this conversation.");
        }
    }

    public static void ValidateMessagingAccess(
        Guid currentUserId,
        Guid firstUserId,
        Guid secondUserId,
        bool isConnectionActive,
        bool isBlocked,
        bool isCurrentUserActive,
        bool isOtherUserActive)
    {
        ValidateParticipant(
            currentUserId,
            firstUserId,
            secondUserId);

        if (!isCurrentUserActive || !isOtherUserActive)
        {
            throw new UnauthorizedAccessException(
                "Messaging is unavailable for inactive accounts.");
        }

        if (isBlocked)
        {
            throw new UnauthorizedAccessException(
                "Messaging is unavailable for this conversation.");
        }

        if (!isConnectionActive)
        {
            throw new ValidationException(
                "An active connection is required.");
        }
    }

    public static void ValidateMessageOwnership(
        Guid currentUserId,
        Guid senderId)
    {
        ConnectMeValidator.ValidateId(
            currentUserId, nameof(currentUserId));

        if (currentUserId != senderId)
        {
            throw new UnauthorizedAccessException(
                "You cannot modify another user's message.");
        }
    }

    public static void ValidateMessageVisibility(
        bool isDeletedForEveryone,
        bool isHiddenForCurrentUser)
    {
        if (isDeletedForEveryone || isHiddenForCurrentUser)
        {
            throw new ValidationException(
                "This message is unavailable.");
        }
    }
}