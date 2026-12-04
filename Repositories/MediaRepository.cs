using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.Interfaces.Repositories;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Repositories;

public sealed class MediaRepository(AppDbContext context) : IMediaRepository
{
    public async Task<(bool Found, string? PhotoKey)> GetProfilePhotoKeyAsync(
        Guid userId, CancellationToken cancellationToken)
    {
        var row = await context.Profiles
            .AsNoTracking()
            .Where(p => p.UserId == userId)
            .Select(p => new { p.PhotoMediaKey })
            .FirstOrDefaultAsync(cancellationToken);

        return row is null ? (false, null) : (true, row.PhotoMediaKey);
    }

    public async Task<bool> SetProfilePhotoKeyAsync(
        Guid userId, string? photoKey, CancellationToken cancellationToken)
    {
        var profile = await context.Profiles
            .FirstOrDefaultAsync(p => p.UserId == userId, cancellationToken);
        if (profile is null) return false;

        profile.PhotoMediaKey = photoKey;
        profile.UpdatedAtUtc = DateTimeOffset.UtcNow;
        await context.SaveChangesAsync(cancellationToken);

        return true;
    }

    public Task<bool> AttractionExistsAsync(
        Guid attractionId, bool activeOnly, CancellationToken cancellationToken) =>
        context.Attractions
            .AsNoTracking()
            .AnyAsync(a => a.AttractionId == attractionId && (!activeOnly || a.IsActive), cancellationToken);

    public async Task<IReadOnlyList<AttractionMedia>> ListAttractionMediaAsync(
        Guid attractionId, CancellationToken cancellationToken) =>
        await context.AttractionMedia
            .AsNoTracking()
            .Where(m => m.AttractionId == attractionId)
            .OrderBy(m => m.SortOrder)
            .ToListAsync(cancellationToken);

    public Task<AttractionMedia?> GetAttractionMediaAsync(
        Guid attractionId, Guid mediaId, CancellationToken cancellationToken) =>
        context.AttractionMedia
            .AsNoTracking()
            .FirstOrDefaultAsync(m => m.AttractionId == attractionId && m.MediaId == mediaId, cancellationToken);

    public async Task AddAttractionMediaAsync(AttractionMedia media, CancellationToken cancellationToken)
    {
        var last = await context.AttractionMedia
            .Where(m => m.AttractionId == media.AttractionId)
            .MaxAsync(m => (int?)m.SortOrder, cancellationToken);

        media.SortOrder = (last ?? -1) + 1;
        context.AttractionMedia.Add(media);
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task RemoveAttractionMediaAsync(AttractionMedia media, CancellationToken cancellationToken)
    {
        await context.AttractionMedia
            .Where(m => m.MediaId == media.MediaId)
            .ExecuteDeleteAsync(cancellationToken);
    }
}
