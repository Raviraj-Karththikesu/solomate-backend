using Solo_Mate_backend.DTOs.Profile;

namespace Solo_Mate_backend.Interfaces.Services;

public interface ISavedPlaceService
{
    Task<IReadOnlyList<SavedPlaceResponse>> GetAllAsync(
        Guid ownerUserId,
        CancellationToken cancellationToken = default);

    Task<SavedPlaceResponse> SaveAsync(
        Guid ownerUserId,
        Guid attractionId,
        CancellationToken cancellationToken = default);

    Task RemoveAsync(
        Guid ownerUserId,
        Guid attractionId,
        CancellationToken cancellationToken = default);
}
