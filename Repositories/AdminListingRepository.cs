using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.DTOs.Administration;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Interfaces.Repositories;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Services.Administration;
using Solo_Mate_backend.Services.ServiceProviders;

namespace Solo_Mate_backend.Repositories;

/// <summary>
/// Administrator review and management of provider listings. In a review, only listings in PendingReview can be decided,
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

        return await RecordAsync(tx, actor, id, eligible, request.Decision, request.Reason, request.ExpectedVersion, "Listing" + request.Decision, now, ct);
    }

    // Which statuses an administrator may move a listing from, and how the provider is told.
    private static (string[] From, string Decision, string Action) Transition(string target) => target switch
    {
        "Published" => (["Unpublished", "Rejected", "ChangesRequested"], "Approved", "ListingRepublished"),
        "Unpublished" => (["Published", "Archived"], "ChangesRequested", "ListingUnpublished"),
        "Archived" => (["Draft", "PendingReview", "Published", "ChangesRequested", "Rejected", "Unpublished"], "Rejected", "ListingDeleted"),
        _ => throw new AdminRequestException(AdminFailure.InvalidInput)
    };

    public async Task<AdminListingDto?> SetStatusAsync(Guid actor, Guid id, AdminListingStatusRequest request, CancellationToken ct)
    {
        var (from, decision, action) = Transition(request.TargetStatus);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        if (!await db.IsEligibleAsync(actor, ct)) throw new AdminRequestException(AdminFailure.Forbidden);

        var now = DateTimeOffset.UtcNow;
        var eligible = Eligible(actor).Where(l => l.ListingId == id);
        var candidates = eligible.Where(l => l.RowVersion == request.ExpectedVersion && from.Contains(l.Status));
        // Same rule as approving a review: only an approved business can have published listings.
        if (request.TargetStatus == "Published")
            candidates = candidates.Where(l => db.ProviderProfiles.Any(p => p.ProviderId == l.ProviderId && p.Status == "Approved"));
        var changed = await candidates.ExecuteUpdateAsync(u => u
            .SetProperty(l => l.Status, request.TargetStatus).SetProperty(l => l.UpdatedAt, now), ct);
        if (changed == 0)
        {
            if (!await eligible.AnyAsync(ct)) return null;
            throw new AdminRequestException(AdminFailure.Conflict);
        }

        return await RecordAsync(tx, actor, id, eligible, decision, request.Reason, request.ExpectedVersion, action, now, ct);
    }

    public async Task<AdminListingDto?> UpdateAsync(Guid actor, Guid id, AdminListingUpdateRequest request, CancellationToken ct)
    {
        static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        if (!await db.IsEligibleAsync(actor, ct)) throw new AdminRequestException(AdminFailure.Forbidden);

        var eligible = Eligible(actor).Where(l => l.ListingId == id);
        var current = await eligible.Select(l => new { l.Status, l.CategoryId }).SingleOrDefaultAsync(ct);
        if (current is null) return null;
        if (current.Status == "Archived") throw new AdminRequestException(AdminFailure.Conflict);

        string title = request.Title.Trim(), type = request.ListingType.Trim();
        string? description = Clean(request.Description), location = Clean(request.LocationLabel), currency = Clean(request.CurrencyCode);
        // Everything past Draft was submitted with a description and a location; keep it that way.
        if ((current.Status != "Draft" && (description is null || location is null)) ||
            ProviderInputValidator.ValidateEffectiveListing(current.CategoryId, type, title, description, location,
                request.PriceMin, request.PriceMax, currency).Count > 0)
            throw new AdminRequestException(AdminFailure.InvalidInput);

        var now = DateTimeOffset.UtcNow;
        var changed = await eligible.Where(l => l.RowVersion == request.ExpectedVersion).ExecuteUpdateAsync(u => u
            .SetProperty(l => l.Title, title).SetProperty(l => l.ListingType, type)
            .SetProperty(l => l.Description, description).SetProperty(l => l.LocationLabel, location)
            .SetProperty(l => l.PriceMin, request.PriceMin).SetProperty(l => l.PriceMax, request.PriceMax)
            .SetProperty(l => l.CurrencyCode, currency).SetProperty(l => l.UpdatedAt, now), ct);
        if (changed == 0) throw new AdminRequestException(AdminFailure.Conflict);

        return await RecordAsync(tx, actor, id, eligible, null, string.Empty, request.ExpectedVersion, "ListingEdited", now, ct);
    }

    // Writes the decision the provider sees (none for an edit) and the audit event, then commits.
    private async Task<AdminListingDto> RecordAsync(IDbContextTransaction tx, Guid actor, Guid id,
        IQueryable<ProviderListing> eligible, string? decisionCode, string reason, byte[] expectedVersion,
        string action, DateTimeOffset now, CancellationToken ct)
    {
        var decision = decisionCode is null ? null : new ListingReviewDecision
        {
            ListingId = id, AdminUserId = actor, Decision = decisionCode, ExpectedVersion = expectedVersion,
            Reason = reason.Trim(), CreatedAt = now
        };
        var audit = new AdminAuditEvent
        {
            ActorUserId = actor, TargetType = "ProviderListing", TargetId = id, CreatedAt = now,
            Action = action
        };
        try
        {
            if (decision is not null) db.ListingReviewDecisions.Add(decision);
            db.AdminAuditEvents.Add(audit);
            await db.SaveChangesAsync(ct);
            var result = await Project(eligible).SingleAsync(ct);
            await tx.CommitAsync(ct);
            return result;
        }
        finally
        {
            if (decision is not null) db.Entry(decision).State = EntityState.Detached;
            db.Entry(audit).State = EntityState.Detached;
        }
    }
}
