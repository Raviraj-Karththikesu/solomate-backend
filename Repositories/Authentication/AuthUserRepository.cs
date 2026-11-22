using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Interfaces.Repositories.Authentication;

namespace Solo_Mate_backend.Repositories.Authentication;

public sealed class AuthUserRepository : IAuthUserRepository
{
    private readonly AppDbContext _context;

    public AuthUserRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task<User?> GetByIdAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return await _context.Users
            .AsTracking()
            .SingleOrDefaultAsync(
                user => user.UserId == userId,
                cancellationToken);
    }

    public async Task<User?> GetByNormalizedEmailAsync(
        string normalizedEmail,
        CancellationToken cancellationToken = default)
    {
        return await _context.Users
            .AsTracking()
            .SingleOrDefaultAsync(
                user => user.NormalizedEmail == normalizedEmail,
                cancellationToken);
    }

    public async Task<bool> ExistsByNormalizedEmailAsync(
        string normalizedEmail,
        CancellationToken cancellationToken = default)
    {
        return await _context.Users
            .AnyAsync(
                user => user.NormalizedEmail == normalizedEmail,
                cancellationToken);
    }

    public async Task AddAsync(
        User user,
        CancellationToken cancellationToken = default)
    {
        await _context.Users.AddAsync(
            user,
            cancellationToken);
    }

    public async Task<User?> GetFreshByIdAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var trackedEntry = _context.ChangeTracker
            .Entries<User>()
            .SingleOrDefault(entry =>
                entry.Entity.UserId == userId);

        if (trackedEntry is not null)
        {
            if (trackedEntry.State != EntityState.Unchanged)
            {
                throw new InvalidOperationException(
                    "Cannot reload a user with pending changes.");
            }

            await trackedEntry.ReloadAsync(
                cancellationToken);

            return trackedEntry.State == EntityState.Detached
                ? null
                : trackedEntry.Entity;
        }

        return await _context.Users
            .AsTracking()
            .SingleOrDefaultAsync(
                user => user.UserId == userId,
                cancellationToken);
    }


    public async Task<User?> GetReadOnlyByIdAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return await _context.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(
                user => user.UserId == userId,
                cancellationToken);
    }


    public async Task<User?> GetReadOnlyByNormalizedEmailAsync(
        string normalizedEmail,
        CancellationToken cancellationToken = default)
    {
        return await _context.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(
                user => user.NormalizedEmail == normalizedEmail,
                cancellationToken);
    }

}
