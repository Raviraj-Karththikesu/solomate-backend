using Solo_Mate_backend.DTOs.Profile;
using Solo_Mate_backend.Exceptions;
using Solo_Mate_backend.Interfaces.Repositories;
using Solo_Mate_backend.Interfaces.Services;

namespace Solo_Mate_backend.Services;

public sealed class ProfileService : IProfileService
{
    private readonly IProfileRepository _profileRepository;

    public ProfileService(IProfileRepository profileRepository)
    {
        _profileRepository = profileRepository;
    }

    public async Task<ProfileIdentityResponse> GetIdentityAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var profile = await _profileRepository.GetIdentityAsync(
            userId,
            cancellationToken);

        if (profile is null)
        {
            throw new NotFoundException("Traveler profile not found.");
        }

        return profile;
    }
}
