using Solo_Mate_backend.DTOs.Settings;

namespace Solo_Mate_backend.Interfaces.Services;

public interface IPersonalEmergencyContactService
{
    Task<IReadOnlyList<EmergencyContactResponse>> GetAllAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<EmergencyContactResponse> GetByIdAsync(
        Guid userId,
        Guid contactId,
        CancellationToken cancellationToken = default);

    Task<EmergencyContactResponse> CreateAsync(
        Guid userId,
        CreateEmergencyContactRequest request,
        CancellationToken cancellationToken = default);

    Task<EmergencyContactResponse> UpdateAsync(
        Guid userId,
        Guid contactId,
        UpdateEmergencyContactRequest request,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(
        Guid userId,
        Guid contactId,
        CancellationToken cancellationToken = default);
}
