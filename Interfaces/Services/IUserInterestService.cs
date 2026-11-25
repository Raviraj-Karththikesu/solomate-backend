using Solo_Mate_backend.DTOs.Profile;

namespace Solo_Mate_backend.Interfaces.Services;

public interface IUserInterestService
{
    Task<IReadOnlyList<TravelInterestResponse>> GetInterestsAsync(
        Guid ownerUserId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<TravelInterestResponse>> UpdateInterestsAsync(
        Guid ownerUserId,
        UpdateTravelInterestsRequest request,
        CancellationToken cancellationToken = default);
}
