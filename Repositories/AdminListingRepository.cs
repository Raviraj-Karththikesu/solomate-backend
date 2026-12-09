using System.Data;
using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.DTOs.Administration;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Interfaces.Repositories;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Services.Administration;

namespace Solo_Mate_backend.Repositories;

/// <summary>
/// Administrator review of provider listings. Only listings in PendingReview can be decided,
/// and only for providers whose profile is Approved; the decision, its reason and an audit event
/// are written in one serializable transaction.
/// </summary>
public sealed class AdminListingRepository(AppDbContext db) : IAdminListingRepository
{
    private IQueryable<ProviderListing> Eligible(Guid actor) =>
        db.ProviderListings.AsNoTracking().Where(l =>
            db.ProviderProfiles.Any(p => p.ProviderId == l.ProviderId && p.OwnerUserId != actor)
            && db.Users.Any(u => u.UserId == actor && u.Role == UserRole.SystemAdministrator && u.IsActive && u.IsEmailVerified));

    private IQueryable<AdminListingDto> Project(IQueryable<ProviderListing> listings) =>
        from l in listings
        join p in db.ProviderProfiles.AsNoTracking() on l.ProviderId equals p.ProviderId
        join c in db.ServiceCategories.AsNoTracking() on l.CategoryId equals c.CategoryId
        join a in db.Attractions.AsNoTracking() on l.AttractionId equals (Guid?)a.AttractionId into places
        from a in places.DefaultIfEmpty()
        select new AdminListingDto(l.ListingId, l.Title, p.BusinessName, c.Name, l.Status, l.UpdatedAt, l.RowVersion,
            l.ListingType, l.Description, l.LocationLabel, a == null ? null : a.Name,
            l.PriceMin, l.PriceMax, l.CurrencyCode,
            (double?)(l.Latitude ?? (a == null ? null : (decimal?)a.Latitude)),
            (double?)(l.Longitude ?? (a == null ? null : (decimal?)a.Longitude)),
            db.ListingMedia
                .Where(m => m.ListingId == l.ListingId && m.MediaType.StartsWith("image/"))
                .OrderBy(m => m.SortOrder).ThenBy(m => m.MediaId)
                .Select(m => (Guid?)m.MediaId)
                .FirstOrDefault());

    public async Task<(string StorageKey, string MediaType)?> GetMediaAsync(Guid actor, Guid id, Guid mediaId, CancellationToken ct)
    {
        var row = await (
            from m in db.ListingMedia.AsNoTracking()
            where m.MediaId == mediaId && m.ListingId == id && m.MediaType.StartsWith("image/")
                  && Eligible(actor).Any(l => l.ListingId == id)
            select new { m.StorageKey, m.MediaType }).FirstOrDefaultAsync(ct);
        return row is null ? null : (row.StorageKey, row.MediaType);
    }

    public async Task<PagedResult<AdminListingDto>> ListAsync(Guid actor, AdminListingQuery query, CancellationToken ct)
    {
        var rows = Eligible(actor);
        if (query.Status != null) rows = rows.Where(l => l.Status == query.Status);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var keyword = query.Search.Trim();
            rows = rows.Where(l => l.Title.Contains(keyword));
        }

        var total = await rows.CountAsync(ct);
        var items = await Project(rows.OrderByDescending(l => l.UpdatedAt).ThenBy(l => l.ListingId)
                .Skip(checked((query.Page - 1) * query.PageSize)).Take(query.PageSize))
            .ToListAsync(ct);

        return new() { Items = items, TotalCount = total, Page = query.Page, PageSize = query.PageSize };
    }

    public async Task<AdminListingDto?> ReviewAsync(Guid actor, Guid id, AdminListingReviewRequest request, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        if (!await db.IsEligibleAsync(actor, ct)) throw new AdminRequestException(AdminFailure.Forbidden);

        var now = DateTimeOffset.UtcNow;
        // The stored decision vocabulary is Approved/ChangesRequested/Rejected; approval publishes.
        var newStatus = request.Decision == "Approved" ? "Published" : request.Decision;
        var eligible = Eligible(actor).Where(l => l.ListingId == id);
        var approvedOnly = eligible.Where(l => db.ProviderProfiles.Any(p => p.ProviderId == l.ProviderId && p.Status == "Approved"));
        var changed = await approvedOnly
            .Where(l => l.RowVersion == request.ExpectedVersion && l.Status == "PendingReview")
            .ExecuteUpdateAsync(u => u.SetProperty(l => l.Status, newStatus).SetProperty(l => l.UpdatedAt, now), ct);
        if (changed == 0)
        {
            if (!await eligible.AnyAsync(ct)) return null;
            throw new AdminRequestException(AdminFailure.Conflict);
        }

        var decision = new ListingReviewDecision
        {
            ListingId = id, AdminUserId = actor, Decision = request.Decision, ExpectedVersion = request.ExpectedVersion,
            Reason = request.Reason.Trim(), CreatedAt = now
        };
        var audit = new AdminAuditEvent
        {
            ActorUserId = actor, TargetType = "ProviderListing", TargetId = id, CreatedAt = now,
            Action = "Listing" + request.Decision
        };
        try
        {
            db.ListingReviewDecisions.Add(decision);
            db.AdminAuditEvents.Add(audit);
            await db.SaveChangesAsync(ct);
            var result = await Project(eligible).SingleAsync(ct);
            await tx.CommitAsync(ct);
            return result;
        }
        finally
        {
            db.Entry(decision).State = EntityState.Detached;
            db.Entry(audit).State = EntityState.Detached;
        }
    }
}
