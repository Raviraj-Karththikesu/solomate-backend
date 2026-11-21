using Solo_Mate_backend.DTOs.Notifications;

namespace Solo_Mate_backend.Interfaces.Services.Notifications;

public interface IDeviceRegistrationService
{
    Task<DeviceRegistrationResponse> RegisterAsync(
        Guid userId,
        Guid sessionId,
        string installationId,
        DeviceRegistrationRequest request,
        CancellationToken cancellationToken = default);

    Task DeactivateAsync(
        Guid userId,
        Guid sessionId,
        string installationId,
        CancellationToken cancellationToken = default);

    Task RevokeSessionAsync(
        Guid userId,
        Guid sessionId,
        CancellationToken cancellationToken = default);
}