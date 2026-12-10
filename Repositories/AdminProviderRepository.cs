using System.Data;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.DTOs.Administration;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Interfaces.Repositories;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Services.Administration;
using Solo_Mate_backend.Services.Administration.Policies;

namespace Solo_Mate_backend.Repositories;

public sealed class AdminProviderRepository(AppDbContext db) : IAdminProviderRepository
{
    private Expression<Func<ProviderProfile, AdminProviderDto>> Projection =>
        p => new AdminProviderDto(p.ProviderId, p.BusinessName, p.Status, p.UpdatedAt, p.RowVersion,
            p.Description,
            db.ServiceCategories.Where(c => c.CategoryId == p.CategoryId).Select(c => c.Name).FirstOrDefault(),
            p.LocationLabel, p.ContactEmail, p.ContactPhone);

    private IQueryable<ProviderProfile> Eligible(Guid actor) =>
        db.ProviderProfiles.AsNoTracking().Where(p => p.OwnerUserId != actor && db.Users.Any(u =>
            u.UserId == p.OwnerUserId && u.Role == UserRole.ServiceProvider && u.IsActive && u.IsEmailVerified)
            && db.Users.Any(u => u.UserId == actor && u.Role == UserRole.SystemAdministrator && u.IsActive && u.IsEmailVerified));

    public async Task<PagedResult<AdminProviderDto>> ListAsync(Guid actor, AdminProviderQuery query, CancellationToken ct)
    {
        var rows = Eligible(actor);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var keyword = query.Search.Trim();
            rows = rows.Where(p => p.BusinessName.Contains(keyword));
        }
        if (query.Status != null) rows = rows.Where(p => p.Status == query.Status);
        var total = await rows.CountAsync(ct);
        var ordered = query.Sort == "oldest" ? rows.OrderBy(p => p.UpdatedAt) : rows.OrderByDescending(p => p.UpdatedAt);
        var items = await ordered.ThenBy(p => p.ProviderId).Skip(checked((query.Page - 1) * query.PageSize))
            .Take(query.PageSize).Select(Projection).ToListAsync(ct);
        return new() { Items = items, TotalCount = total, Page = query.Page, PageSize = query.PageSize };
    }

    public Task<AdminProviderDto?> GetAsync(Guid actor, Guid id, CancellationToken ct) =>
        Eligible(actor).Where(p => p.ProviderId == id).Select(Projection).SingleOrDefaultAsync(ct);

    public async Task<AdminProviderDto?> ReviewAsync(Guid actor, Guid id, AdminProviderReviewRequest request, CancellationToken ct)
    {
        if (request.Decision is not ("Approved" or "Rejected" or "ChangesRequested") || string.IsNullOrWhiteSpace(request.Reason)
            || request.Reason.Length > 1000 || !ReportConcurrencyPolicy.IsValidVersion(request.ExpectedVersion))
            throw new AdminRequestException(AdminFailure.InvalidInput);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        if (!await db.IsEligibleAsync(actor, ct)) throw new AdminRequestException(AdminFailure.Forbidden);

        var now = DateTimeOffset.UtcNow;
        var eligible = Eligible(actor).Where(p => p.ProviderId == id);
        var changed = await eligible.Where(p => p.RowVersion == request.ExpectedVersion && p.Status == "PendingReview")
            .ExecuteUpdateAsync(u => u.SetProperty(p => p.Status, request.Decision).SetProperty(p => p.UpdatedAt, now), ct);
        if (changed == 0)
        {
            if (!await eligible.AnyAsync(ct)) return null;
            throw new AdminRequestException(AdminFailure.Conflict);
        }
        var decision = new ProviderReviewDecision
        {
            ProviderId = id, AdminUserId = actor, Decision = request.Decision, ExpectedVersion = request.ExpectedVersion,
            Reason = request.Reason.Trim(), CreatedAt = now
        };
        var audit = new AdminAuditEvent
        {
            ActorUserId = actor, TargetType = "ProviderProfile", TargetId = id, CreatedAt = now,
            Action = "Provider" + request.Decision
        };
        try
        {
            db.ProviderReviewDecisions.Add(decision);
            db.AdminAuditEvents.Add(audit);
            await db.SaveChangesAsync(ct);
            var result = await eligible.Select(Projection).SingleAsync(ct);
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
