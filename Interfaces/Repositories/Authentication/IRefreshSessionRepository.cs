using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Interfaces.Repositories.Authentication;

using Solo_Mate_backend.Enums;

public interface IRefreshSessionRepository
{
    Task<bool> IsBearerEligibleAsync(
        Guid userId, Guid tokenFamilyId, UserRole role, DateTime utcNow,
        CancellationToken cancellationToken = default);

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
