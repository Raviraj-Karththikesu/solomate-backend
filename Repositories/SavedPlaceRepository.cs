using System.Data;
using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.DTOs.Profile;
using Solo_Mate_backend.Interfaces.Repositories;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Repositories;

public sealed class SavedPlaceRepository
    : ISavedPlaceRepository
{
    private readonly AppDbContext _dbContext;

    public SavedPlaceRepository(
        AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    // READ ALL OWN SAVED PLACES

    public async Task<IReadOnlyList<SavedPlaceResponse>?> GetAllAsync(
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

        var places = await (
            from saved in _dbContext.SavedPlaces
                .AsNoTracking()

            join attraction in _dbContext.Attractions
                .AsNoTracking()

                on saved.AttractionId
                equals attraction.AttractionId

            where saved.UserId == ownerUserId

            orderby attraction.Name,
                attraction.AttractionId

            select new SavedPlaceResponse
            {
                AttractionId = attraction.AttractionId,
                DistrictId = attraction.DistrictId,
                Name = attraction.Name,
                Description = attraction.Description,
                IsActive = attraction.IsActive
            })
            .ToListAsync(cancellationToken);

        await transaction.CommitAsync(
            cancellationToken);

        return places.AsReadOnly();
    }

    // SAVE AN ATTRACTION

    public async Task<SavedPlaceWriteResult> SaveAsync(
        Guid ownerUserId,
        Guid attractionId,
        CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        // Verify current Traveler eligibility and
        // serialize concurrent writes for the same owner.

        var identity = await ProfileOwnerAccess.LockAsync(
            _dbContext,
            ownerUserId,
            cancellationToken);

        if (identity is null)
        {
            return new SavedPlaceWriteResult(
                SavedPlaceWriteStatus.IneligibleTraveler);
        }

        if (attractionId == Guid.Empty)
        {
            return new SavedPlaceWriteResult(
                SavedPlaceWriteStatus.IneligibleAttraction);
        }

        var attraction = await _dbContext.Attractions
            .AsNoTracking()

            .Where(item =>
                item.AttractionId == attractionId)

            .Select(item => new SavedPlaceResponse
            {
                AttractionId = item.AttractionId,
                DistrictId = item.DistrictId,
                Name = item.Name,
                Description = item.Description,
                IsActive = item.IsActive
            })

            .SingleOrDefaultAsync(
                cancellationToken);

        if (attraction is null)
        {
            return new SavedPlaceWriteResult(
                SavedPlaceWriteStatus.IneligibleAttraction);
        }

        var alreadySaved = await _dbContext.SavedPlaces

            .AnyAsync(
                item =>
                    item.UserId == ownerUserId &&
                    item.AttractionId == attractionId,

                cancellationToken);

        // Repeated saves do not create duplicate rows.
        // Existing saved records remain accessible even
        // if the attraction later becomes inactive.

        if (alreadySaved)
        {
            await transaction.CommitAsync(
                cancellationToken);

            return new SavedPlaceWriteResult(
                SavedPlaceWriteStatus.AlreadySaved,
                attraction);
        }

        // Only active attractions can be newly saved.

        if (!attraction.IsActive)
        {
            return new SavedPlaceWriteResult(
                SavedPlaceWriteStatus.IneligibleAttraction);
        }

        var savedPlace = new SavedPlace
        {
            UserId = ownerUserId,
            AttractionId = attractionId
        };

        _dbContext.SavedPlaces.Add(
            savedPlace);

        try
        {
            await _dbContext.SaveChangesAsync(
                cancellationToken);

            await transaction.CommitAsync(
                cancellationToken);

            return new SavedPlaceWriteResult(
                SavedPlaceWriteStatus.Saved,
                attraction);
        }
        finally
        {
            _dbContext.Entry(savedPlace).State =
                EntityState.Detached;
        }
    }

    // REMOVE OWN SAVED ATTRACTION

    public async Task<SavedPlaceWriteResult> RemoveAsync(
        Guid ownerUserId,
        Guid attractionId,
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
            return new SavedPlaceWriteResult(
                SavedPlaceWriteStatus.IneligibleTraveler);
        }

        // Remove only the owner's saved record.
        // Do not delete the attraction catalogue entry.

        var affectedRows = await _dbContext.SavedPlaces

            .Where(item =>
                item.UserId == ownerUserId &&
                item.AttractionId == attractionId)

            .ExecuteDeleteAsync(
                cancellationToken);

        if (affectedRows > 1)
        {
            throw new DbUpdateConcurrencyException(
                "Unexpected saved-place delete count.");
        }

        await transaction.CommitAsync(
            cancellationToken);

        return new SavedPlaceWriteResult(
            affectedRows == 1
                ? SavedPlaceWriteStatus.Removed
                : SavedPlaceWriteStatus.NotFound);
    }
}
