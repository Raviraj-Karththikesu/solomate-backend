using System.Data;
using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.DTOs.Profile;
using Solo_Mate_backend.Interfaces.Repositories;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Repositories;

public sealed class UserInterestRepository
    : IUserInterestRepository
{
    private readonly AppDbContext _dbContext;

    public UserInterestRepository(
        AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    // READ OWN PERSISTED INTERESTS

    public async Task<IReadOnlyList<TravelInterestResponse>?> GetInterestsAsync(
        Guid ownerUserId,
        CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        var identity = await ProfileOwnerAccess.LockAsync(
            _dbContext,
            ownerUserId,
            cancellationToken);

        if (identity is null)
        {
            return null;
        }

        var interests = await (
            from selection in _dbContext.UserInterests
                .AsNoTracking()

            join interest in _dbContext.Interests
                .AsNoTracking()

                on selection.InterestId
                equals interest.InterestId

            where selection.UserId == ownerUserId

            orderby interest.Name, interest.InterestId

            select new TravelInterestResponse
            {
                InterestId = interest.InterestId,
                Name = interest.Name
            })
            .ToListAsync(cancellationToken);

        await transaction.CommitAsync(
            cancellationToken);

        return interests.AsReadOnly();
    }

    // ATOMIC REPLACEMENT OF OWN INTERESTS

    public async Task<UserInterestWriteResult> ReplaceInterestsAsync(
        Guid ownerUserId,
        IReadOnlyCollection<Guid> interestIds,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(
            interestIds);

        // Snapshot request data before asynchronous work.
        var requestedIds = interestIds.ToArray();

        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        // Serialize competing replacement operations
        // for the same owner.

        var identity = await ProfileOwnerAccess.LockAsync(
            _dbContext,
            ownerUserId,
            cancellationToken);

        if (identity is null)
        {
            return new UserInterestWriteResult(
                UserInterestWriteStatus.IneligibleTraveler,
                null);
        }

        // Defensive repository-level input checks.

        if (requestedIds.Contains(Guid.Empty) ||
            requestedIds.Distinct().Count() !=
                requestedIds.Length)
        {
            return new UserInterestWriteResult(
                UserInterestWriteStatus.InvalidInterestSelection,
                null);
        }

        var validatedInterests =
            new List<TravelInterestResponse>();

        // Validate every requested catalogue entry
        // before changing persisted selections.

        if (requestedIds.Length > 0)
        {
            validatedInterests = await _dbContext.Interests
                .AsNoTracking()

                .Where(interest =>
                    interest.IsActive &&
                    requestedIds.Contains(
                        interest.InterestId))

                .OrderBy(interest => interest.Name)
                .ThenBy(interest => interest.InterestId)

                .Select(interest =>
                    new TravelInterestResponse
                    {
                        InterestId = interest.InterestId,
                        Name = interest.Name
                    })

                .ToListAsync(cancellationToken);

            if (validatedInterests.Count !=
                requestedIds.Length)
            {
                return new UserInterestWriteResult(
                    UserInterestWriteStatus.InvalidInterestSelection,
                    null);
            }
        }

        // Read existing selections inside the transaction.

        var existingIds = await _dbContext.UserInterests
            .AsNoTracking()

            .Where(selection =>
                selection.UserId == ownerUserId)

            .Select(selection =>
                selection.InterestId)

            .ToListAsync(cancellationToken);

        var idsToRemove = existingIds
            .Except(requestedIds)
            .ToArray();

        var idsToAdd = requestedIds
            .Except(existingIds)
            .ToArray();

        // Remove only obsolete selections.
        // Empty requestedIds removes every existing selection.

        if (idsToRemove.Length > 0)
        {
            var removedCount =
                await _dbContext.UserInterests

                    .Where(selection =>
                        selection.UserId == ownerUserId &&
                        idsToRemove.Contains(
                            selection.InterestId))

                    .ExecuteDeleteAsync(
                        cancellationToken);

            if (removedCount != idsToRemove.Length)
            {
                throw new DbUpdateConcurrencyException(
                    "Interest selections changed unexpectedly.");
            }
        }

        // Add only new selections.
        // Retain unchanged selections to avoid
        // duplicate composite-key tracking.

        var additions = idsToAdd

            .Select(interestId => new UserInterest
            {
                UserId = ownerUserId,
                InterestId = interestId
            })

            .ToArray();

        try
        {
            if (additions.Length > 0)
            {
                _dbContext.UserInterests.AddRange(
                    additions);

                await _dbContext.SaveChangesAsync(
                    cancellationToken);
            }

            // Removals and additions commit together.

            await transaction.CommitAsync(
                cancellationToken);

            return new UserInterestWriteResult(
                UserInterestWriteStatus.Updated,
                validatedInterests.AsReadOnly());
        }
        finally
        {
            foreach (var addition in additions)
            {
                _dbContext.Entry(addition).State =
                    EntityState.Detached;
            }
        }
    }
}
