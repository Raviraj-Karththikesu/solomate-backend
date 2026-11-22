using Solo_Mate_backend.DTOs.Profile;

namespace Solo_Mate_backend.Interfaces.Repositories;

public interface ISavedPlaceRepository
{
    // Null means that the account is not an eligible Traveler.
    // An empty list means that the Traveler has no saved places.

    Task<IReadOnlyList<SavedPlaceResponse>?> GetAllAsync(
        Guid ownerUserId,
        CancellationToken cancellationToken = default);

    // Validate current account eligibility.
    // Validate attraction existence and active catalogue status
    // before creating a new saved-place record.
    // Prevent duplicate records, including concurrent saves.

    Task<SavedPlaceWriteResult> SaveAsync(
        Guid ownerUserId,
        Guid attractionId,
        CancellationToken cancellationToken = default);

    // Remove only the authenticated owner's saved entry.
    // Existing inactive attractions may also be removed.

    Task<SavedPlaceWriteResult> RemoveAsync(
        Guid ownerUserId,
        Guid attractionId,
        CancellationToken cancellationToken = default);
}
