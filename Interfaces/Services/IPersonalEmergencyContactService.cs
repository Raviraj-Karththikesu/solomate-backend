using Solo_Mate_backend.DTOs.Settings;

namespace Solo_Mate_backend.Interfaces.Services;

public interface IPersonalEmergencyContactService
{
    Task<IReadOnlyList<EmergencyContactResponse>> GetAllAsync(
        Guid ownerUserId,
        CancellationToken cancellationToken = default);

    Task<EmergencyContactResponse> GetByIdAsync(
        Guid ownerUserId,
        Guid contactId,
        CancellationToken cancellationToken = default);

    Task<EmergencyContactResponse> CreateAsync(
        Guid ownerUserId,
        CreateEmergencyContactRequest request,
        CancellationToken cancellationToken = default);

    Task<EmergencyContactResponse> UpdateAsync(
        Guid ownerUserId,
        Guid contactId,
        UpdateEmergencyContactRequest request,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(
        Guid ownerUserId,
        Guid contactId,
        CancellationToken cancellationToken = default);
}
