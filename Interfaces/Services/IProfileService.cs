using Solo_Mate_backend.DTOs.Profile;

namespace Solo_Mate_backend.Interfaces.Services;

public interface IProfileService
{
    Task<ProfileIdentityResponse> GetIdentityAsync(
        Guid userId,
        CancellationToken cancellationToken = default);
}
