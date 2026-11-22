using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Interfaces.Repositories.Authentication;

namespace Solo_Mate_backend.Repositories.Authentication;

public sealed class RefreshSessionRepository
    : IRefreshSessionRepository
{
    private readonly AppDbContext _context;

    public RefreshSessionRepository(AppDbContext context)
    {
        _context = context;
    }

    public Task<bool> IsBearerEligibleAsync(
        Guid userId, Guid tokenFamilyId, UserRole role, DateTime utcNow,
        CancellationToken cancellationToken = default)
    {
        return EligibleSessions(_context.Users.AsNoTracking(), _context.RefreshSessions.AsNoTracking(),
            userId, tokenFamilyId, role, utcNow).AnyAsync(cancellationToken);
    }

    internal static IQueryable<RefreshSession> EligibleSessions(
        IQueryable<User> users, IQueryable<RefreshSession> sessions,
        Guid userId, Guid tokenFamilyId, UserRole role, DateTime utcNow)
    {
        return from session in sessions
               join user in users on session.UserId equals user.UserId
               where user.UserId == userId && user.IsActive && user.IsEmailVerified && user.Role == role
                  && session.TokenFamilyId == tokenFamilyId && session.RevokedAt == null
                  && session.ReplacedBySessionId == null && session.ExpiresAt > utcNow
               select session;
    }

    public async Task<RefreshSession?> GetByIdAsync(
        Guid sessionId,
        CancellationToken cancellationToken = default)
    {
        return await _context.RefreshSessions
            .AsTracking()
            .SingleOrDefaultAsync(
                session => session.SessionId == sessionId,
                cancellationToken);
    }

    public async Task<RefreshSession?> GetByTokenHashAsync(
        byte[] tokenHash,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(tokenHash);

        if (tokenHash.Length != 32)
        {
            throw new ArgumentException(
                "Token hash must contain exactly 32 bytes.",
                nameof(tokenHash));
        }

        return await _context.RefreshSessions
            .AsTracking()
            .SingleOrDefaultAsync(
                session => session.TokenHash == tokenHash,
                cancellationToken);
    }

    public async Task<IReadOnlyList<RefreshSession>>
        GetByTokenFamilyIdAsync(
            Guid userId,
            Guid tokenFamilyId,
            CancellationToken cancellationToken = default)
    {
        return await _context.RefreshSessions
            .AsTracking()
            .Where(session =>
                session.UserId == userId &&
                session.TokenFamilyId == tokenFamilyId)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<RefreshSession>>
        GetUnrevokedByUserIdAsync(
            Guid userId,
            CancellationToken cancellationToken = default)
    {
        return await _context.RefreshSessions
            .AsTracking()
            .Where(session =>
                session.UserId == userId &&
                session.RevokedAt == null)
            .ToListAsync(cancellationToken);
    }

    public async Task AddAsync(
        RefreshSession session,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(session);

        if (session.TokenHash is not { Length: 32 })
        {
            throw new ArgumentException(
                "Token hash must contain exactly 32 bytes.",
                nameof(session));
        }

        await _context.RefreshSessions.AddAsync(
            session,
            cancellationToken);
    }

    public async Task<RefreshSession?> GetReadOnlyByTokenHashAsync(
        byte[] tokenHash,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(tokenHash);

        if (tokenHash.Length != 32)
        {
            throw new ArgumentException(
                "Token hash must contain exactly 32 bytes.",
                nameof(tokenHash));
        }

        return await _context.RefreshSessions
            .AsNoTracking()
            .SingleOrDefaultAsync(
                session => session.TokenHash == tokenHash,
                cancellationToken);
    }


    public async Task<RefreshSession?> GetFreshByTokenHashAsync(
        byte[] tokenHash,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(tokenHash);

        cancellationToken.ThrowIfCancellationRequested();

        if (tokenHash.Length != 32)
        {
            throw new ArgumentException(
                "Token hash must contain exactly 32 bytes.",
                nameof(tokenHash));
        }

        var trackedEntry = _context.ChangeTracker
            .Entries<RefreshSession>()
            .SingleOrDefault(entry =>
                entry.Entity.TokenHash.SequenceEqual(tokenHash));

        if (trackedEntry is not null)
        {
            if (trackedEntry.State != EntityState.Unchanged)
            {
                throw new InvalidOperationException(
                    "Cannot reload a session with pending changes.");
            }

            await trackedEntry.ReloadAsync(
                cancellationToken);

            if (trackedEntry.State == EntityState.Detached)
            {
                return null;
            }

            return trackedEntry.Entity.TokenHash
                .SequenceEqual(tokenHash)
                    ? trackedEntry.Entity
                    : null;
        }

        return await _context.RefreshSessions
            .AsTracking()
            .SingleOrDefaultAsync(
                session => session.TokenHash == tokenHash,
                cancellationToken);
    }
}
