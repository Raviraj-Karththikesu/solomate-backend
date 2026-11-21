using Solo_Mate_backend.DTOs.Notifications;

namespace Solo_Mate_backend.Interfaces.Repositories.Notifications;

public interface IDeviceRegistrationRepository
{
    /// <summary>
    /// Atomically registers or rebinds an installation.
    /// Requires authenticated session and trusted rebind authority.
    /// Rotate registration generation when ownership,
    /// session or token association changes.
    /// Encrypt tokens and enforce token hash uniqueness.
    /// </summary>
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

    Task RevokeSessionRegistrationsAsync(
        Guid userId,
        Guid sessionId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DeviceRegistrationContextDto>>
        GetActiveRegistrationsAsync(
            Guid userId,
            CancellationToken cancellationToken = default);

    Task<DeviceRegistrationContextDto?> GetRegistrationAsync(
        Guid deviceTokenId,
        CancellationToken cancellationToken = default);

    Task<bool> IsCurrentRegistrationAsync(
        Guid userId,
        Guid sessionId,
        Guid deviceTokenId,
        Guid registrationGeneration,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Never deactivate a replacement registration.
    /// Require the original generation to match.
    /// </summary>
    Task<bool> DeactivateGenerationAsync(
        Guid deviceTokenId,
        Guid registrationGeneration,
        CancellationToken cancellationToken = default);
}