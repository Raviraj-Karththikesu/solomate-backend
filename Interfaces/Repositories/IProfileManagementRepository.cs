using Solo_Mate_backend.DTOs.Profile;

namespace Solo_Mate_backend.Interfaces.Repositories;

public interface IProfileManagementRepository : IProfileRepository
{
    Task<ProfileResponse?> GetProfileAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<ProfileWriteResult> UpdateProfileAsync(
        Guid userId,
        string? bio,
        string? countryCode,
        IReadOnlyCollection<string> languages,
        byte[] expectedRowVersion,
        CancellationToken cancellationToken = default);
}
