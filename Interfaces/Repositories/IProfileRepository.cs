using Solo_Mate_backend.DTOs.Profile;

namespace Solo_Mate_backend.Interfaces.Repositories;

public interface IProfileRepository
{
    Task<ProfileIdentityResponse?> GetIdentityAsync(
        Guid userId,
        CancellationToken cancellationToken = default);
}
