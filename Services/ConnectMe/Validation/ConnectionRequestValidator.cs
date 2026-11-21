using System;
using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.Services.ConnectMe.Validation;

public static class ConnectionRequestValidator
{
    public static void ValidateSendRequest(
        Guid senderId,
        Guid? recipientId)
    {
        ConnectMeValidator.ValidateId(
            recipientId, nameof(recipientId));

        ConnectMeValidator.ValidateDifferentUsers(
            senderId, recipientId!.Value);
    }

    public static void ValidateAccept(
        Guid currentUserId,
        Guid recipientId,
        string status,
        byte[]? version)
    {
        ConnectMeValidator.ValidateId(
            currentUserId, nameof(currentUserId));

        ConnectMeValidator.ValidateVersion(version);

        if (currentUserId != recipientId)
        {
            throw new UnauthorizedAccessException(
                "Only the recipient can accept this request.");
        }

        ValidatePendingStatus(status);
    }

    public static void ValidateDecline(
        Guid currentUserId,
        Guid recipientId,
        string status,
        byte[]? version)
    {
        ConnectMeValidator.ValidateId(
            currentUserId, nameof(currentUserId));

        ConnectMeValidator.ValidateVersion(version);

        if (currentUserId != recipientId)
        {
            throw new UnauthorizedAccessException(
                "Only the recipient can decline this request.");
        }

        ValidatePendingStatus(status);
    }

    public static void ValidateCancel(
        Guid currentUserId,
        Guid senderId,
        string status,
        byte[]? version)
    {
        ConnectMeValidator.ValidateId(
            currentUserId, nameof(currentUserId));

        ConnectMeValidator.ValidateVersion(version);

        if (currentUserId != senderId)
        {
            throw new UnauthorizedAccessException(
                "Only the sender can cancel this request.");
        }

        ValidatePendingStatus(status);
    }

    private static void ValidatePendingStatus(string status)
    {
        if (!string.Equals(
            status,
            "Pending",
            StringComparison.Ordinal))
        {
            throw new ValidationException(
                "Only pending requests can be modified.");
        }
    }
}