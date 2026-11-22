using Solo_Mate_backend.Services.HelpMe.Eligibility;

namespace Solo_Mate_backend.Interfaces.Repositories.HelpMe;

public interface IHelperEligibilityRepository
{
    Task<HelperEligibilityContext?> GetEligibilityContextAsync(
        Guid requestId,
        Guid helperUserId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<HelperEligibilityContext>>
        GetDiscoveryCandidatesAsync(
            Guid requestId,
            CancellationToken cancellationToken);
}
