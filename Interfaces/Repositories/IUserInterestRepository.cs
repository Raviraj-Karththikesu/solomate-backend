using Solo_Mate_backend.DTOs.Profile;

namespace Solo_Mate_backend.Interfaces.Repositories;

public interface IUserInterestRepository
{
    Task<IReadOnlyList<TravelInterestResponse>> GetInterestsAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyCollection<Guid>> GetAvailableInterestIdsAsync(
        IReadOnlyCollection<Guid> interestIds,
        CancellationToken cancellationToken = default);

    // Replace the owner's selected interests atomically.
    Task ReplaceInterestsAsync(
        Guid userId,
        IReadOnlyCollection<Guid> interestIds,
        CancellationToken cancellationToken = default);
}
