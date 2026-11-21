using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Interfaces.Repositories.Authentication;

namespace Solo_Mate_backend.Repositories.Authentication;

public sealed class VerificationChallengeRepository
    : IVerificationChallengeRepository
{
    private readonly AppDbContext _context;

    public VerificationChallengeRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task<VerificationChallenge?> GetByIdAsync(
        Guid challengeId,
        CancellationToken cancellationToken = default)
    {
        return await _context.VerificationChallenges
            .AsTracking()
            .SingleOrDefaultAsync(
                challenge => challenge.ChallengeId == challengeId,
                cancellationToken);
    }

    public async Task<IReadOnlyList<VerificationChallenge>>
        GetUnconsumedByUserAndPurposeAsync(
            Guid userId,
            string purpose,
            CancellationToken cancellationToken = default)
    {
        return await _context.VerificationChallenges
            .AsTracking()
            .Where(challenge =>
                challenge.UserId == userId &&
                challenge.Purpose == purpose &&
                challenge.ConsumedAt == null)
            .ToListAsync(cancellationToken);
    }

    public async Task<VerificationChallenge?>
        GetLatestByUserAndPurposeAsync(
            Guid userId,
            string purpose,
            CancellationToken cancellationToken = default)
    {
        return await _context.VerificationChallenges
            .AsTracking()
            .Where(challenge =>
                challenge.UserId == userId &&
                challenge.Purpose == purpose)
            .OrderByDescending(challenge => challenge.SentAt)
            .ThenByDescending(challenge => challenge.ChallengeId)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task AddAsync(
        VerificationChallenge challenge,
        CancellationToken cancellationToken = default)
    {
        await _context.VerificationChallenges.AddAsync(
            challenge,
            cancellationToken);
    }

    public async Task<VerificationChallenge?> GetReadOnlyByIdAsync(
        Guid challengeId,
        CancellationToken cancellationToken = default)
    {
        return await _context.VerificationChallenges
            .AsNoTracking()
            .SingleOrDefaultAsync(
                challenge => challenge.ChallengeId == challengeId,
                cancellationToken);
    }


    public async Task<VerificationChallenge?> GetFreshByIdAsync(
        Guid challengeId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var trackedEntry = _context.ChangeTracker
            .Entries<VerificationChallenge>()
            .SingleOrDefault(entry =>
                entry.Entity.ChallengeId == challengeId);

        if (trackedEntry is not null)
        {
            if (trackedEntry.State != EntityState.Unchanged)
            {
                throw new InvalidOperationException(
                    "Cannot reload a challenge with pending changes.");
            }

            await trackedEntry.ReloadAsync(
                cancellationToken);

            return trackedEntry.State == EntityState.Detached
                ? null
                : trackedEntry.Entity;
        }

        return await _context.VerificationChallenges
            .AsTracking()
            .SingleOrDefaultAsync(
                challenge =>
                    challenge.ChallengeId == challengeId,
                cancellationToken);
    }
}
