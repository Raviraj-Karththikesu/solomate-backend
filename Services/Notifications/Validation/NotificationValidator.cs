using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.Services.Notifications.Validation;

public static class NotificationValidator
{
    public static void ValidateId(
        Guid value,
        string fieldName)
    {
        if (value == Guid.Empty)
        {
            throw new ValidationException(
                $"{fieldName} must be a valid identifier.");
        }
    }

    public static void ValidateOptionalId(
        Guid? value,
        string fieldName)
    {
        if (value.HasValue)
        {
            ValidateId(value.Value, fieldName);
        }
    }

    public static void ValidateRequiredId(
        Guid? value,
        string fieldName)
    {
        if (!value.HasValue || value.Value == Guid.Empty)
        {
            throw new ValidationException(
                $"{fieldName} is required.");
        }
    }

    public static void ValidateRequiredText(
        string? value,
        string fieldName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ValidationException(
                $"{fieldName} is required.");
        }
    }

    public static void ValidateUtc(
        DateTime value,
        string fieldName)
    {
        if (value == default ||
            value.Kind != DateTimeKind.Utc)
        {
            throw new ValidationException(
                $"{fieldName} must be a valid UTC timestamp.");
        }
    }

    public static void ValidateAccount(
        Guid userId,
        Guid sessionId)
    {
        ValidateId(userId, nameof(userId));
        ValidateId(sessionId, nameof(sessionId));
    }

    public static void ValidateOpaqueValue(
        string? value,
        string fieldName)
    {
        ValidateRequiredText(value, fieldName);

        if (value!.Any(c =>
            char.IsControl(c) || char.IsWhiteSpace(c)))
        {
            throw new ValidationException(
                $"{fieldName} has an invalid format.");
        }
    }
}