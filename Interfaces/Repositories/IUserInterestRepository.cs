using Solo_Mate_backend.DTOs.Profile;

namespace Solo_Mate_backend.Interfaces.Repositories;

public interface IUserInterestRepository
{
    // Null represents an ineligible or missing Traveler.
    // An empty collection represents no selected interests.

    Task<IReadOnlyList<TravelInterestResponse>?> GetInterestsAsync(
        Guid ownerUserId,
        CancellationToken cancellationToken = default);

    // Validate current account eligibility and all selected
    // interests inside the same persistence transaction.
    //
    // Serialize competing replacements for the same owner.
    // Replace all selections atomically.
    // An empty collection clears existing selections.
    // Invalid selections must not change persisted data.

    Task<UserInterestWriteResult> ReplaceInterestsAsync(
        Guid ownerUserId,
        IReadOnlyCollection<Guid> interestIds,
        CancellationToken cancellationToken = default);
}
