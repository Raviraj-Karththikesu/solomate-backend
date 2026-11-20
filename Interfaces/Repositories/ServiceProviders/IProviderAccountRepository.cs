using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Interfaces.Repositories.ServiceProviders;

public interface IProviderAccountRepository
{
    Task<User?> GetByUserIdAsync(
        Guid userId,
        CancellationToken cancellationToken = default);
}
