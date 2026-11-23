using System.Data;
using System.Linq.Expressions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.DTOs.Administration;
using Solo_Mate_backend.Exceptions;
using Solo_Mate_backend.Interfaces.Repositories;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Services.Administration;
using Solo_Mate_backend.Services.Administration.Policies;

namespace Solo_Mate_backend.Repositories;

public sealed class AdminCategoryRepository(
    AppDbContext db, AdminCategoryPolicy policy)
    : IAdminCategoryRepository
{
    private const string Target = "ServiceCategory";

    private static readonly Expression<Func<ServiceCategory, AdminCategoryDto>>
        Projection = c => new AdminCategoryDto(
            c.CategoryId, c.Name, c.Slug, c.IsActive,
            c.SafetyRuleCode, c.CreatedAt, c.UpdatedAt, c.RowVersion);

    private static AdminCategoryDto Map(ServiceCategory c) => new(
        c.CategoryId, c.Name, c.Slug, c.IsActive,
        c.SafetyRuleCode, c.CreatedAt, c.UpdatedAt, c.RowVersion);

    private async Task RequireActorAsync(Guid actor, CancellationToken ct)
    {
        if (actor == Guid.Empty || !await db.IsEligibleAsync(actor, ct))
            throw new AdminRequestException(AdminFailure.Forbidden);
    }

    public async Task<PagedResult<AdminCategoryDto>> ListAsync(
        Guid actor, AdminCategoryQuery query, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, ct);

        await RequireActorAsync(actor, ct);

        if (query.Page < 1 || query.PageSize is < 1 or > 100 ||
            ((long)query.Page - 1) * query.PageSize > int.MaxValue)
            throw new AdminRequestException(AdminFailure.InvalidInput);

        var rows = db.ServiceCategories.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim();
            rows = rows.Where(c =>
                c.Name.Contains(search) || c.Slug.Contains(search));
        }

        if (query.IsActive.HasValue)
            rows = rows.Where(c => c.IsActive == query.IsActive.Value);

        var count = await rows.CountAsync(ct);

        var items = await rows
            .OrderBy(c => c.Name)
            .ThenBy(c => c.CategoryId)
            .Skip(checked((query.Page - 1) * query.PageSize))
            .Take(query.PageSize)
            .Select(Projection)
            .ToListAsync(ct);

        await tx.CommitAsync(ct);

        return new PagedResult<AdminCategoryDto>
        {
            Items = items,
            TotalCount = count,
            Page = query.Page,
            PageSize = query.PageSize
        };
    }

    public async Task<AdminCategoryDto?> GetAsync(
        Guid actor, Guid id, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, ct);

        await RequireActorAsync(actor, ct);

        var result = await db.ServiceCategories.AsNoTracking()
            .Where(c => c.CategoryId == id)
            .Select(Projection)
            .SingleOrDefaultAsync(ct);

        await tx.CommitAsync(ct);
        return result;
    }

    private static bool IsConflict(SqlException ex) =>
        ex.Number is 1205 or 2601 or 2627;

    private async Task<AdminCategoryDto> WriteAsync(
        Guid actor,
        Func<Task<(ServiceCategory Category, string Action)>> operation,
        CancellationToken ct)
    {
        ServiceCategory? category = null;
        AdminAuditEvent? audit = null;

        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable, ct);

            await RequireActorAsync(actor, ct);

            // Do not accidentally persist unrelated pending changes.
            if (db.ChangeTracker.HasChanges())
                throw new InvalidOperationException(
                    "Unexpected pending database changes.");

            var result = await operation();
            category = result.Category;

            audit = new AdminAuditEvent
            {
                ActorUserId = actor,
                Action = result.Action,
                TargetType = Target,
                TargetId = category.CategoryId,
                CreatedAt = DateTimeOffset.UtcNow,
                CorrelationId = Guid.NewGuid().ToString("N")
            };

            db.AdminAuditEvents.Add(audit);

            await db.SaveChangesAsync(ct);

            var dto = Map(category);

            await tx.CommitAsync(ct);

            return dto;
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new AdminRequestException(AdminFailure.Conflict);
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is SqlException sql && IsConflict(sql))
        {
            throw new AdminRequestException(AdminFailure.Conflict);
        }
        catch (SqlException ex) when (IsConflict(ex))
        {
            throw new AdminRequestException(AdminFailure.Conflict);
        }
        catch (InvalidOperationException ex) when (
            (ex.InnerException is SqlException direct &&
                IsConflict(direct)) ||
            (ex.InnerException is DbUpdateException update &&
                update.InnerException is SqlException wrapped &&
                IsConflict(wrapped)))
        {
            // EF Core may wrap a SQL Server deadlock victim
            // or another recognized SQL conflict in its
            // non-retrying execution strategy.
            // The failed transaction has already been disposed.
            // Report a conflict without replaying the mutation.
            throw new AdminRequestException(AdminFailure.Conflict);
        }
        finally
        {
            if (category is not null)
                db.Entry(category).State = EntityState.Detached;

            if (audit is not null)
                db.Entry(audit).State = EntityState.Detached;
        }
    }

    private async Task<ServiceCategory> LoadForWriteAsync(
        Guid id, byte[] version, CancellationToken ct)
    {
        if (id == Guid.Empty || !AdminCategoryPolicy.IsValidVersion(version))
            throw new AdminRequestException(AdminFailure.InvalidInput);

        // Detached until all eligibility and lifecycle checks succeed.
        var category = await db.ServiceCategories.AsNoTracking()
            .SingleOrDefaultAsync(c => c.CategoryId == id, ct)
            ?? throw new NotFoundException("Service category not found.");

        if (!category.RowVersion.SequenceEqual(version))
            throw new AdminRequestException(AdminFailure.Conflict);

        return category;
    }

    public Task<AdminCategoryDto> CreateAsync(
        Guid actor, AdminCategoryCreateRequest request, CancellationToken ct)
    {
        if (!AdminCategoryPolicy.IsValidName(request.Name) ||
            !AdminCategoryPolicy.IsValidSlug(request.Slug))
            throw new AdminRequestException(AdminFailure.InvalidInput);

        return WriteAsync(actor, async () =>
        {
            if (await db.ServiceCategories.AnyAsync(
                c => c.Slug == request.Slug, ct))
                throw new AdminRequestException(AdminFailure.Conflict);

            var now = DateTimeOffset.UtcNow;

            var category = new ServiceCategory
            {
                CategoryId = Guid.NewGuid(),
                Name = request.Name.Trim(),
                Slug = request.Slug,
                IsActive = false,
                SafetyRuleCode = null,
                CreatedAt = now,
                UpdatedAt = now
            };

            db.ServiceCategories.Add(category);

            return (category, "ServiceCategoryCreated");
        }, ct);
    }

    public Task<AdminCategoryDto> UpdateAsync(
        Guid actor, Guid id, AdminCategoryUpdateRequest request,
        CancellationToken ct)
    {
        if (!AdminCategoryPolicy.IsValidName(request.Name))
            throw new AdminRequestException(AdminFailure.InvalidInput);

        return WriteAsync(actor, async () =>
        {
            var category = await LoadForWriteAsync(
                id, request.ExpectedVersion, ct);

            var name = request.Name.Trim();

            if (string.Equals(category.Name, name, StringComparison.Ordinal))
                throw new AdminRequestException(AdminFailure.Conflict);

            db.ServiceCategories.Attach(category);

            category.Name = name;

            var now = DateTimeOffset.UtcNow;

            category.UpdatedAt = now > category.UpdatedAt
                ? now : category.UpdatedAt.AddTicks(1);

            return (category, "ServiceCategoryUpdated");
        }, ct);
    }

    public Task<AdminCategoryDto> SetStatusAsync(
        Guid actor, Guid id, AdminCategoryStatusRequest request,
        CancellationToken ct)
    {
        if (!request.IsActive.HasValue)
            throw new AdminRequestException(AdminFailure.InvalidInput);

        return WriteAsync(actor, async () =>
        {
            var category = await LoadForWriteAsync(
                id, request.ExpectedVersion, ct);

            var active = request.IsActive.Value;

            if (category.IsActive == active)
                throw new AdminRequestException(AdminFailure.Conflict);

            if (active && !policy.CanActivate(
                category.Slug, category.SafetyRuleCode))
                throw new AdminRequestException(AdminFailure.Conflict);

            // Conservative interim rule:
            // preserve every existing listing and its category reference.
            if (!active && await db.ProviderListings.AnyAsync(
                l => l.CategoryId == id, ct))
                throw new AdminRequestException(AdminFailure.Conflict);

            db.ServiceCategories.Attach(category);

            category.IsActive = active;

            var now = DateTimeOffset.UtcNow;

            category.UpdatedAt = now > category.UpdatedAt
                ? now : category.UpdatedAt.AddTicks(1);

            return (category, active
                ? "ServiceCategoryActivated"
                : "ServiceCategoryDeactivated");
        }, ct);
    }
}
