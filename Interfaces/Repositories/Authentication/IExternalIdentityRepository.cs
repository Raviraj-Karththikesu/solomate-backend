using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Interfaces.Repositories.Authentication;

public interface IExternalIdentityRepository
{
    Task<ExternalIdentity?> GetByProviderAndSubjectAsync(
        string provider,
        string providerSubject,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ExternalIdentity>> GetByUserIdAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task AddAsync(
        ExternalIdentity identity,
        CancellationToken cancellationToken = default);
}
