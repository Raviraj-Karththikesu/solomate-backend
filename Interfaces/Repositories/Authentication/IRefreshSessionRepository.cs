using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Interfaces.Repositories.Authentication;

public interface IRefreshSessionRepository
{
    Task<RefreshSession?> GetByIdAsync(
        Guid sessionId,
        CancellationToken cancellationToken = default);

    Task<RefreshSession?> GetByTokenHashAsync(
        byte[] tokenHash,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<RefreshSession>> GetByTokenFamilyIdAsync(
        Guid userId,
        Guid tokenFamilyId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<RefreshSession>> GetUnrevokedByUserIdAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task AddAsync(
        RefreshSession session,
        CancellationToken cancellationToken = default);

    Task<RefreshSession?> GetReadOnlyByTokenHashAsync(
        byte[] tokenHash,
        CancellationToken cancellationToken = default);


    Task<RefreshSession?> GetFreshByTokenHashAsync(
        byte[] tokenHash,
        CancellationToken cancellationToken = default);
}
