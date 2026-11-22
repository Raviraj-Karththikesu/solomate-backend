using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Interfaces.Repositories.Authentication;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Repositories.Authentication;

namespace SoloMate.Jwt.ComponentTests;

// Executes the production LINQ predicate over isolated data. No SQL connection
// or transaction is involved. Unexpected mutation or tracking calls fail the test.
internal sealed class EligibilityFixture : IRefreshSessionRepository
{
    internal User Account { get; } = new() { IsEmailVerified = true };
    internal List<User> Users { get; } = [];
    internal List<RefreshSession> Sessions { get; } = [];
    internal int Calls { get; private set; }
    internal bool Unavailable { get; set; }
    internal CancellationToken LastCancellation { get; private set; }

    public Task<bool> IsBearerEligibleAsync(Guid userId, Guid tokenFamilyId, UserRole role,
        DateTime utcNow, CancellationToken cancellationToken = default)
    {
        Calls++;
        LastCancellation = cancellationToken;
        cancellationToken.ThrowIfCancellationRequested();
        if (Unavailable)
            throw new InvalidOperationException("Test store unavailable.");

        return Task.FromResult(RefreshSessionRepository.EligibleSessions(
            Users.AsQueryable(), Sessions.AsQueryable(), userId, tokenFamilyId, role, utcNow).Any());
    }

    public Task<RefreshSession?> GetByIdAsync(Guid sessionId, CancellationToken cancellationToken) =>
        throw new NotSupportedException();
    public Task<RefreshSession?> GetByTokenHashAsync(byte[] tokenHash, CancellationToken cancellationToken) =>
        throw new NotSupportedException();
    public Task<IReadOnlyList<RefreshSession>> GetByTokenFamilyIdAsync(Guid userId, Guid tokenFamilyId,
        CancellationToken cancellationToken) => throw new NotSupportedException();
    public Task<IReadOnlyList<RefreshSession>> GetUnrevokedByUserIdAsync(Guid userId,
        CancellationToken cancellationToken) => throw new NotSupportedException();
    public Task AddAsync(RefreshSession session, CancellationToken cancellationToken) =>
        throw new NotSupportedException();
    public Task<RefreshSession?> GetReadOnlyByTokenHashAsync(byte[] tokenHash, CancellationToken cancellationToken) =>
        throw new NotSupportedException();
    public Task<RefreshSession?> GetFreshByTokenHashAsync(byte[] tokenHash, CancellationToken cancellationToken) =>
        throw new NotSupportedException();
}
