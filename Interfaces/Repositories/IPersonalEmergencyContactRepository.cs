using Solo_Mate_backend.DTOs.Settings;

namespace Solo_Mate_backend.Interfaces.Repositories;

public interface IPersonalEmergencyContactRepository
{
    // Null: missing or ineligible Traveler.
    // Empty list: eligible Traveler with no contacts.

    Task<IReadOnlyList<EmergencyContactResponse>?> GetAllAsync(
        Guid ownerUserId,
        CancellationToken cancellationToken = default);

    Task<EmergencyContactResponse?> GetByIdAsync(
        Guid ownerUserId,
        Guid contactId,
        CancellationToken cancellationToken = default);

    Task<EmergencyContactResponse?> CreateAsync(
        Guid ownerUserId,
        CreateEmergencyContactRequest request,
        CancellationToken cancellationToken = default);

    Task<EmergencyContactResponse?> UpdateAsync(
        Guid ownerUserId,
        Guid contactId,
        UpdateEmergencyContactRequest request,
        CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(
        Guid ownerUserId,
        Guid contactId,
        CancellationToken cancellationToken = default);
}
