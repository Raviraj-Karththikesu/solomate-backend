using System.ComponentModel.DataAnnotations;
using Solo_Mate_backend.DTOs.Notifications;

namespace Solo_Mate_backend.Services.Notifications.Validation;

public static class DeviceRegistrationValidator
{
    public static void ValidateRegistration(
        Guid userId,
        Guid sessionId,
        string installationId,
        DeviceRegistrationRequest request)
    {
        NotificationValidator.ValidateAccount(
            userId, sessionId);

        ValidateInstallationId(installationId);

        ArgumentNullException.ThrowIfNull(request);

        if (!string.Equals(
            request.Platform,
            "android",
            StringComparison.Ordinal))
        {
            throw new ValidationException(
                "Only the android platform is supported.");
        }

        NotificationValidator.ValidateOpaqueValue(
            request.Token, "Token");
    }

    public static void ValidateDeactivation(
        Guid userId,
        Guid sessionId,
        string installationId)
    {
        NotificationValidator.ValidateAccount(
            userId, sessionId);

        ValidateInstallationId(installationId);
    }

    public static void ValidateInstallationId(
        string installationId)
    {
        NotificationValidator.ValidateOpaqueValue(
            installationId,
            nameof(installationId));

        if (installationId.Length > 128)
        {
            throw new ValidationException(
                "InstallationId cannot exceed 128 characters.");
        }
    }
}