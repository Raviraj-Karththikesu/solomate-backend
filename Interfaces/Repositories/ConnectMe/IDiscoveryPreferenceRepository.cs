using Solo_Mate_backend.DTOs.ConnectMe;

namespace Solo_Mate_backend.Interfaces.Repositories.ConnectMe;

public interface IDiscoveryPreferenceRepository
{
    /// <summary>Returns the caller's settings; a traveler who never opted in is not discoverable.</summary>
    Task<DiscoveryPreferencesDto> GetAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<DiscoveryPreferencesDto> UpsertAsync(
        Guid userId,
        DiscoveryPreferencesDto preferences,
        CancellationToken cancellationToken = default);
}
