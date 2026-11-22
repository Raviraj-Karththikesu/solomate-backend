using Solo_Mate_backend.DTOs.Profile;

namespace Solo_Mate_backend.Interfaces.Repositories;

public interface IProfileManagementRepository : IProfileRepository
{
    Task<ProfileResponse?> GetProfileAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<ProfileWriteResult> CreateProfileAsync(
        Guid userId,
        string displayName,
        string countryCode,
        string? city,
        string? bio,
        CancellationToken cancellationToken = default);

    Task<ProfileWriteResult> UpdateProfileAsync(
        Guid userId,
        string displayName,
        string countryCode,
        string? city,
        string? bio,
        byte[] expectedRowVersion,
        CancellationToken cancellationToken = default);
}
