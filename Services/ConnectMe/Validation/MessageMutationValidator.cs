using System;
using System.ComponentModel.DataAnnotations;
using Solo_Mate_backend.DTOs.ConnectMe;

namespace Solo_Mate_backend.Services.ConnectMe.Validation;

public static class MessageMutationValidator
{
    public static void ValidateEditMessage(
        Guid currentUserId,
        Guid messageId,
        Guid senderId,
        string messageKind,
        bool isDeletedForEveryone,
        bool isHiddenForCurrentUser,
        EditMessageRequestDto request)
    {
        ArgumentNullException.ThrowIfNull(request);

        ConnectMeValidator.ValidateId(
            messageId, nameof(messageId));

        ChatAccessValidator.ValidateMessageOwnership(
            currentUserId, senderId);

        ChatAccessValidator.ValidateMessageVisibility(
            isDeletedForEveryone,
            isHiddenForCurrentUser);

        ConnectMeValidator.ValidateVersion(
            request.ExpectedVersion);

        ConnectMeValidator.ValidateMessageText(
            request.Content);

        if (!string.Equals(
            messageKind,
            "Text",
            StringComparison.Ordinal))
        {
            throw new ValidationException(
                "Only text messages can be edited.");
        }
    }

    public static void ValidateDeleteForMe(
        Guid currentUserId,
        Guid messageId,
        MutationOperationRequestDto request)
    {
        ArgumentNullException.ThrowIfNull(request);

        ConnectMeValidator.ValidateId(
            currentUserId, nameof(currentUserId));

        ConnectMeValidator.ValidateId(
            messageId, nameof(messageId));

        ConnectMeValidator.ValidateOperationId(
            request.OperationId);
    }

    [Obsolete(
        "Legacy compatibility only. Use DeleteForEveryoneRequestDto with an eight-byte ExpectedVersion.",
        true)]
    public static void ValidateDeleteForEveryone(
        Guid currentUserId,
        Guid messageId,
        Guid senderId,
        MutationOperationRequestDto request)
    {
        throw new NotSupportedException(
            "Legacy global deletion validation is disabled. " +
            "An eight-byte ExpectedVersion is required.");
    }

    // Version-aware validation for the approved global deletion
    // persistence contract. Runtime activation remains deferred.
    public static void ValidateDeleteForEveryone(
        Guid currentUserId,
        Guid messageId,
        Guid senderId,
        DeleteForEveryoneRequestDto request)
    {
        ArgumentNullException.ThrowIfNull(request);

        ConnectMeValidator.ValidateId(
            currentUserId, nameof(currentUserId));

        ConnectMeValidator.ValidateId(
            messageId, nameof(messageId));

        ConnectMeValidator.ValidateOperationId(
            request.OperationId);

        ConnectMeValidator.ValidateVersion(
            request.ExpectedVersion);

        ChatAccessValidator.ValidateMessageOwnership(
            currentUserId, senderId);
    }

    public static void ValidateChatMutation(
        Guid currentUserId,
        Guid connectionId,
        MutationOperationRequestDto request)
    {
        ArgumentNullException.ThrowIfNull(request);

        ConnectMeValidator.ValidateId(
            currentUserId, nameof(currentUserId));

        ConnectMeValidator.ValidateId(
            connectionId, nameof(connectionId));

        ConnectMeValidator.ValidateOperationId(
            request.OperationId);
    }
}
