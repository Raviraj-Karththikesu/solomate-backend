using System;
using System.ComponentModel.DataAnnotations;
using Solo_Mate_backend.DTOs.ConnectMe;

namespace Solo_Mate_backend.Services.ConnectMe.Validation;

public static class ChatPreferencesValidator
{
    public static void ValidateUpdate(
        Guid currentUserId,
        Guid connectionId,
        UpdateChatPreferencesDto request)
    {
        ArgumentNullException.ThrowIfNull(request);

        ConnectMeValidator.ValidateId(
            currentUserId, nameof(currentUserId));

        ConnectMeValidator.ValidateId(
            connectionId, nameof(connectionId));

        ConnectMeValidator.ValidateVersion(
            request.ExpectedVersion);

        if (!request.IsPinned.HasValue &&
            !request.IsMuted.HasValue &&
            !request.IsArchived.HasValue &&
            !request.MarkedUnread.HasValue)
        {
            throw new ValidationException(
                "At least one chat preference must be provided.");
        }
    }

    public static void ValidateInboxRequest(
        Guid currentUserId,
        ChatInboxRequestDto request)
    {
        ArgumentNullException.ThrowIfNull(request);

        ConnectMeValidator.ValidateId(
            currentUserId, nameof(currentUserId));

        ConnectMeValidator.ValidatePagination(
            request.Limit);
    }
}