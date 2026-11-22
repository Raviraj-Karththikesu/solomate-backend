using System;
using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.Services.ConnectMe.Validation;

public static class ConnectMeValidator
{
    public static void ValidateId(
        Guid? id,
        string fieldName)
    {
        if (!id.HasValue || id.Value == Guid.Empty)
        {
            throw new ValidationException(
                $"{fieldName} must be a valid identifier.");
        }
    }

    public static void ValidateDifferentUsers(
        Guid currentUserId,
        Guid targetUserId)
    {
        ValidateId(currentUserId, nameof(currentUserId));
        ValidateId(targetUserId, nameof(targetUserId));

        if (currentUserId == targetUserId)
        {
            throw new ValidationException(
                "You cannot perform this action on yourself.");
        }
    }

    public static void ValidateVersion(byte[]? version)
    {
        if (version == null || version.Length != 8)
        {
            throw new ValidationException(
                "A valid 8-byte version token is required.");
        }
    }

    public static void ValidatePagination(int limit)
    {
        if (limit < 1 || limit > 50)
        {
            throw new ValidationException(
                "Page limit must be between 1 and 50.");
        }
    }

    public static void ValidateOperationId(Guid? operationId)
    {
        ValidateId(operationId, nameof(operationId));
    }

    public static void ValidateMessageText(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new ValidationException(
                "Message text cannot be empty.");
        }

        if (text.Length > 2000)
        {
            throw new ValidationException(
                "Message text cannot exceed 2000 characters.");
        }
    }
}