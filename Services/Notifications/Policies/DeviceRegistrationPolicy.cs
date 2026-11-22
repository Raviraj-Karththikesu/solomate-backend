using Solo_Mate_backend.DTOs.Notifications;
using Solo_Mate_backend.Interfaces.Repositories.Notifications;
using Solo_Mate_backend.Services.Notifications.Validation;

namespace Solo_Mate_backend.Services.Notifications.Policies;

public sealed class DeviceRegistrationPolicy
{
    private readonly IDeviceRegistrationRepository _repository;
    private readonly NotificationAccountPolicy _accountPolicy;

    public DeviceRegistrationPolicy(
        IDeviceRegistrationRepository repository,
        NotificationAccountPolicy accountPolicy)
    {
        _repository = repository
            ?? throw new ArgumentNullException(nameof(repository));

        _accountPolicy = accountPolicy
            ?? throw new ArgumentNullException(nameof(accountPolicy));
    }

    public async Task ValidateRegistrationAsync(
        Guid userId,
        Guid sessionId,
        string installationId,
        DeviceRegistrationRequest request,
        CancellationToken cancellationToken = default)
    {
        DeviceRegistrationValidator.ValidateRegistration(
            userId,
            sessionId,
            installationId,
            request);

        await _accountPolicy.ValidateAccessAsync(
            userId,
            sessionId,
            cancellationToken);

        // Trusted installation rebind authority and
        // token ownership must be checked atomically
        // by the approved registration implementation.
    }

    public async Task ValidateDeactivationAsync(
        Guid userId,
        Guid sessionId,
        string installationId,
        CancellationToken cancellationToken = default)
    {
        DeviceRegistrationValidator.ValidateDeactivation(
            userId, sessionId, installationId);

        await _accountPolicy.ValidateAccessAsync(
            userId,
            sessionId,
            cancellationToken);

        // Repository must restrict deactivation
        // to the authorized registration.
    }

    public async Task<bool> IsCurrentRegistrationAsync(
        Guid userId,
        Guid sessionId,
        Guid deviceTokenId,
        Guid registrationGeneration,
        CancellationToken cancellationToken = default)
    {
        NotificationValidator.ValidateId(
            deviceTokenId, nameof(deviceTokenId));

        NotificationValidator.ValidateId(
            registrationGeneration,
            nameof(registrationGeneration));

        await _accountPolicy.ValidateAccessAsync(
            userId,
            sessionId,
            cancellationToken);

        var registration =
            await _repository.GetRegistrationAsync(
                deviceTokenId,
                cancellationToken);

        if (registration is null ||
            !registration.IsActive ||
            registration.DeviceTokenId != deviceTokenId ||
            registration.UserId != userId ||
            registration.SessionId != sessionId ||
            registration.RegistrationGeneration !=
                registrationGeneration ||
            registration.Platform != "android")
        {
            return false;
        }

        return await _repository.IsCurrentRegistrationAsync(
            userId,
            sessionId,
            deviceTokenId,
            registrationGeneration,
            cancellationToken);
    }
}