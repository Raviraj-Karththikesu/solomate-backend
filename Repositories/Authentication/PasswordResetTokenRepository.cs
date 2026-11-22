using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Interfaces.Repositories.Authentication;

namespace Solo_Mate_backend.Repositories.Authentication;

public sealed class PasswordResetTokenRepository
    : IPasswordResetTokenRepository
{
    private readonly AppDbContext _context;

    public PasswordResetTokenRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task<PasswordResetToken?> GetByTokenHashAsync(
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

        return await _context.PasswordResetTokens
            .AsTracking()
            .SingleOrDefaultAsync(
                token => token.TokenHash == tokenHash,
                cancellationToken);
    }

    public async Task<IReadOnlyList<PasswordResetToken>>
        GetUnusedByUserAndPurposeAsync(
            Guid userId,
            string purpose,
            CancellationToken cancellationToken = default)
    {
        return await _context.PasswordResetTokens
            .AsTracking()
            .Where(token =>
                token.UserId == userId &&
                token.Purpose == purpose &&
                token.UsedAt == null)
            .ToListAsync(cancellationToken);
    }

    public async Task AddAsync(
        PasswordResetToken resetToken,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(resetToken);

        if (resetToken.TokenHash is not { Length: 32 })
        {
            throw new ArgumentException(
                "Token hash must contain exactly 32 bytes.",
                nameof(resetToken));
        }

        await _context.PasswordResetTokens.AddAsync(
            resetToken,
            cancellationToken);
    }

    public async Task<PasswordResetToken?>
        GetFreshByTokenHashAsync(
            byte[] tokenHash,
            CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(tokenHash);

        cancellationToken.ThrowIfCancellationRequested();

        if (tokenHash.Length != 32)
        {
            throw new ArgumentException(
                "Invalid reset token hash.",
                nameof(tokenHash));
        }

        var trackedEntry = _context.ChangeTracker
            .Entries<PasswordResetToken>()
            .SingleOrDefault(entry =>
                entry.Entity.TokenHash.SequenceEqual(
                    tokenHash));

        if (trackedEntry is not null)
        {
            if (trackedEntry.State != EntityState.Unchanged)
            {
                throw new InvalidOperationException(
                    "Cannot reload a reset token with pending changes.");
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

        return await GetByTokenHashAsync(
            tokenHash,
            cancellationToken);
    }


    public async Task<PasswordResetToken?> GetReadOnlyByTokenHashAsync(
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

        return await _context.PasswordResetTokens
            .AsNoTracking()
            .SingleOrDefaultAsync(
                token => token.TokenHash == tokenHash,
                cancellationToken);
    }

}
