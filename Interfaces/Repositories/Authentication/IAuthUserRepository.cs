using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Interfaces.Repositories.Authentication;

public interface IAuthUserRepository
{
    Task<User?> GetByIdAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<User?> GetByNormalizedEmailAsync(
        string normalizedEmail,
        CancellationToken cancellationToken = default);

    Task<bool> ExistsByNormalizedEmailAsync(
        string normalizedEmail,
        CancellationToken cancellationToken = default);

    Task AddAsync(
        User user,
        CancellationToken cancellationToken = default);

    Task<User?> GetFreshByIdAsync(
        Guid userId,
        CancellationToken cancellationToken = default);


    Task<User?> GetReadOnlyByIdAsync(
        Guid userId,
        CancellationToken cancellationToken = default);


    Task<User?> GetReadOnlyByNormalizedEmailAsync(
        string normalizedEmail,
        CancellationToken cancellationToken = default);

}
