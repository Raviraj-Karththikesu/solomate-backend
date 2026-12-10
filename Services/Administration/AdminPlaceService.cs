using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Security.Claims;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.DTOs.Administration;
using Solo_Mate_backend.Exceptions;
using Solo_Mate_backend.Interfaces.Repositories;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Repositories;

namespace Solo_Mate_backend.Services.Administration;

/// <summary>A catalogue place as an administrator manages it (the same Attractions row Trip Planning offers).</summary>
public sealed class AdminPlaceDto
{
    public Guid AttractionId { get; init; }
    public Guid DistrictId { get; init; }
    public string DistrictName { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string? Description { get; init; }
    public decimal? Latitude { get; init; }
    public decimal? Longitude { get; init; }
    public int? DefaultVisitMinutes { get; init; }
    public string? HoursSource { get; init; }
    public bool IsActive { get; init; }

    /// <summary>Interest tags travelers filter by in Trip Planning.</summary>
    public IReadOnlyList<AdminInterestDto> Interests { get; set; } = [];

    /// <summary>How many photos travelers see for this place.</summary>
    public int PhotoCount { get; set; }
}

/// <summary>An active interest an administrator can tag a place with.</summary>
public sealed class AdminInterestDto
{
    public Guid InterestId { get; init; }
    public string Name { get; init; } = string.Empty;
}

public sealed class AdminPlaceWriteRequest
{
    [Required]
    public Guid? DistrictId { get; init; }

    [Required]
    [StringLength(200, MinimumLength = 2)]
    public string Name { get; init; } = string.Empty;

    [StringLength(2000)]
    public string? Description { get; init; }

    [Required]
    [Range(-90, 90)]
    public decimal? Latitude { get; init; }

    [Required]
    [Range(-180, 180)]
    public decimal? Longitude { get; init; }

    [Range(1, 1440)]
    public int? DefaultVisitMinutes { get; init; }

    /// <summary>Free text opening hours, e.g. "06:00-19:00".</summary>
    [StringLength(500)]
    public string? HoursSource { get; init; }

    /// <summary>
    /// The place's interest tags. Null leaves the current tags unchanged (older admin
    /// clients do not send it); an empty list removes every tag.
    /// </summary>
    [MaxLength(MaxInterests)]
    public IReadOnlyList<Guid>? InterestIds { get; init; }

    public const int MaxInterests = 20;
}

public sealed class AdminPlaceStatusRequest
{
    [Required]
    public bool? IsActive { get; init; }
}

public sealed class AdminPlaceQuery
{
    [StringLength(100)]
    public string? Search { get; init; }

    public Guid? DistrictId { get; init; }

    public bool? IsActive { get; init; }

    /// <summary>Only places tagged with this interest.</summary>
    public Guid? InterestId { get; init; }

    /// <summary>True: only places with no interest tags (they never match an interest filter).</summary>
    public bool? MissingInterests { get; init; }

    /// <summary>True: only places with no photos.</summary>
    public bool? MissingPhotos { get; init; }

    [Range(1, int.MaxValue)]
    public int Page { get; init; } = 1;

    [Range(1, 100)]
    public int PageSize { get; init; } = 20;
}

/// <summary>An active district an administrator can place a catalogue place in.</summary>
public sealed class AdminDistrictDto
{
    public Guid DistrictId { get; init; }
    public string Name { get; init; } = string.Empty;
}

public interface IAdminPlaceService
{
    Task<IReadOnlyList<AdminDistrictDto>> ListDistrictsAsync(ClaimsPrincipal principal, CancellationToken ct);

    Task<IReadOnlyList<AdminInterestDto>> ListInterestsAsync(ClaimsPrincipal principal, CancellationToken ct);

    Task<PagedResult<AdminPlaceDto>> ListAsync(ClaimsPrincipal principal, AdminPlaceQuery query, CancellationToken ct);

    Task<AdminPlaceDto> GetAsync(ClaimsPrincipal principal, Guid id, CancellationToken ct);

    Task<AdminPlaceDto> CreateAsync(ClaimsPrincipal principal, AdminPlaceWriteRequest request, CancellationToken ct);

    Task<AdminPlaceDto> UpdateAsync(ClaimsPrincipal principal, Guid id, AdminPlaceWriteRequest request, CancellationToken ct);

    Task<AdminPlaceDto> SetStatusAsync(ClaimsPrincipal principal, Guid id, AdminPlaceStatusRequest request, CancellationToken ct);
}

/// <summary>
/// Catalogue place management for system administrators. Every change is
/// audited (AdminAuditEvents, target type Attraction). A place is never
/// deleted: deactivating hides it from travelers and providers while trips and
/// Local Lens content that already refer to it keep their link. Places do not
/// carry a row version, so the last save wins; the audit trail shows who saved.
/// </summary>
public sealed class AdminPlaceService(
    AppDbContext db,
    IAdminAuditRepository eligibility) : IAdminPlaceService
{
    private const string Target = "Attraction";

    private async Task<Guid> AuthorizeAsync(ClaimsPrincipal principal, CancellationToken ct)
    {
        var actor = await Policies.AdminAuditAuthorizationPolicy
            .ResolveAuthorizedAdministratorAsync(principal, eligibility, ct)
            ?? throw new AdminRequestException(AdminFailure.Forbidden);

        if (!await db.IsEligibleAsync(actor, ct))
        {
            throw new AdminRequestException(AdminFailure.Forbidden);
        }

        return actor;
    }

    private static void Validate(object request)
    {
        if (!Validator.TryValidateObject(request, new ValidationContext(request), null, true))
        {
            throw new AdminRequestException(AdminFailure.InvalidInput);
        }
    }

    private static string? Clean(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private IQueryable<AdminPlaceDto> Projected() =>
        from attraction in db.Attractions.AsNoTracking()
        join district in db.Districts.AsNoTracking() on attraction.DistrictId equals district.DistrictId
        select new AdminPlaceDto
        {
            AttractionId = attraction.AttractionId,
            DistrictId = attraction.DistrictId,
            DistrictName = district.Name,
            Name = attraction.Name,
            Description = attraction.Description,
            Latitude = attraction.Latitude!.Value,
            Longitude = attraction.Longitude!.Value,
            DefaultVisitMinutes = attraction.DefaultVisitMinutes,
            HoursSource = attraction.HoursSource,
            IsActive = attraction.IsActive
        };

    public async Task<PagedResult<AdminPlaceDto>> ListAsync(
        ClaimsPrincipal principal, AdminPlaceQuery query, CancellationToken ct)
    {
        await AuthorizeAsync(principal, ct);
        Validate(query);

        var rows = Projected();
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            rows = rows.Where(p => p.Name.Contains(term) || p.DistrictName.Contains(term));
        }
        if (query.DistrictId.HasValue)
        {
            rows = rows.Where(p => p.DistrictId == query.DistrictId);
        }
        if (query.IsActive.HasValue)
        {
            rows = rows.Where(p => p.IsActive == query.IsActive);
        }
        if (query.InterestId.HasValue)
        {
            rows = rows.Where(p => db.AttractionInterests.Any(ai =>
                ai.AttractionId == p.AttractionId && ai.InterestId == query.InterestId));
        }
        if (query.MissingInterests == true)
        {
            rows = rows.Where(p => !db.AttractionInterests.Any(ai => ai.AttractionId == p.AttractionId));
        }
        if (query.MissingPhotos == true)
        {
            rows = rows.Where(p => !db.AttractionMedia.Any(m => m.AttractionId == p.AttractionId));
        }

        var count = await rows.CountAsync(ct);
        var items = await rows
            .OrderBy(p => p.Name)
            .ThenBy(p => p.AttractionId)
            .Skip(checked((query.Page - 1) * query.PageSize))
            .Take(query.PageSize)
            .ToListAsync(ct);
        await FillTagsAsync(items, ct);

        return new PagedResult<AdminPlaceDto>
        {
            Items = items,
            TotalCount = count,
            Page = query.Page,
            PageSize = query.PageSize
        };
    }

    public async Task<IReadOnlyList<AdminDistrictDto>> ListDistrictsAsync(ClaimsPrincipal principal, CancellationToken ct)
    {
        await AuthorizeAsync(principal, ct);

        return await db.Districts.AsNoTracking()
            .Where(d => d.IsActive)
            .OrderBy(d => d.Name)
            .Select(d => new AdminDistrictDto { DistrictId = d.DistrictId, Name = d.Name })
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<AdminInterestDto>> ListInterestsAsync(ClaimsPrincipal principal, CancellationToken ct)
    {
        await AuthorizeAsync(principal, ct);

        return await db.Interests.AsNoTracking()
            .Where(i => i.IsActive)
            .OrderBy(i => i.Name)
            .Select(i => new AdminInterestDto { InterestId = i.InterestId, Name = i.Name })
            .ToListAsync(ct);
    }

    public async Task<AdminPlaceDto> GetAsync(ClaimsPrincipal principal, Guid id, CancellationToken ct)
    {
        await AuthorizeAsync(principal, ct);
        if (id == Guid.Empty)
        {
            throw new AdminRequestException(AdminFailure.InvalidInput);
        }

        var place = await Projected().SingleOrDefaultAsync(p => p.AttractionId == id, ct)
            ?? throw new NotFoundException("Place not found.");
        await FillTagsAsync([place], ct);

        return place;
    }

    /// <summary>Adds interest tags and photo counts to already-loaded places (two queries, not one per place).</summary>
    private async Task FillTagsAsync(IReadOnlyList<AdminPlaceDto> places, CancellationToken ct)
    {
        if (places.Count == 0)
        {
            return;
        }

        var ids = places.Select(p => p.AttractionId).ToArray();
        var tags = await (
                from link in db.AttractionInterests.AsNoTracking()
                join interest in db.Interests.AsNoTracking() on link.InterestId equals interest.InterestId
                where ids.Contains(link.AttractionId)
                orderby interest.Name
                select new { link.AttractionId, interest.InterestId, interest.Name })
            .ToListAsync(ct);
        var photos = await db.AttractionMedia.AsNoTracking()
            .Where(m => ids.Contains(m.AttractionId))
            .GroupBy(m => m.AttractionId)
            .Select(g => new { AttractionId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.AttractionId, x => x.Count, ct);

        foreach (var place in places)
        {
            place.Interests = tags
                .Where(t => t.AttractionId == place.AttractionId)
                .Select(t => new AdminInterestDto { InterestId = t.InterestId, Name = t.Name })
                .ToList();
            place.PhotoCount = photos.GetValueOrDefault(place.AttractionId);
        }
    }

    /// <summary>Replaces a place's interest tags; null keeps them. Unknown or inactive interests are rejected.</summary>
    private async Task SetInterestsAsync(Guid attractionId, IReadOnlyList<Guid>? interestIds, CancellationToken ct)
    {
        if (interestIds is null)
        {
            return;
        }

        var wanted = interestIds.Distinct().ToArray();
        if (wanted.Contains(Guid.Empty) || wanted.Length > AdminPlaceWriteRequest.MaxInterests)
        {
            throw new AdminRequestException(AdminFailure.InvalidInput);
        }
        var known = await db.Interests.AsNoTracking()
            .CountAsync(i => wanted.Contains(i.InterestId) && i.IsActive, ct);
        if (known != wanted.Length)
        {
            throw new AdminRequestException(AdminFailure.InvalidInput);
        }

        var current = await db.AttractionInterests
            .Where(ai => ai.AttractionId == attractionId)
            .ToListAsync(ct);
        db.AttractionInterests.RemoveRange(current.Where(c => !wanted.Contains(c.InterestId)));
        foreach (var id in wanted.Where(id => current.All(c => c.InterestId != id)))
        {
            db.AttractionInterests.Add(new AttractionInterest { AttractionId = attractionId, InterestId = id });
        }
    }

    public async Task<AdminPlaceDto> CreateAsync(
        ClaimsPrincipal principal, AdminPlaceWriteRequest request, CancellationToken ct)
    {
        var actor = await AuthorizeAsync(principal, ct);
        Validate(request);

        return await WriteAsync(actor, "ATTRACTION_CREATE", async () =>
        {
            await RequireDistrictAsync(request.DistrictId!.Value, ct);
            var name = request.Name.Trim();
            await RequireUniqueAsync(request.DistrictId.Value, name, null, ct);

            var place = new Attraction
            {
                AttractionId = Guid.NewGuid(),
                DistrictId = request.DistrictId.Value,
                Name = name,
                Description = Clean(request.Description),
                Latitude = request.Latitude!.Value,
                Longitude = request.Longitude!.Value,
                DefaultVisitMinutes = request.DefaultVisitMinutes,
                HoursSource = Clean(request.HoursSource),
                IsActive = true
            };
            db.Attractions.Add(place);
            await SetInterestsAsync(place.AttractionId, request.InterestIds, ct);

            return place;
        }, ct);
    }

    public async Task<AdminPlaceDto> UpdateAsync(
        ClaimsPrincipal principal, Guid id, AdminPlaceWriteRequest request, CancellationToken ct)
    {
        var actor = await AuthorizeAsync(principal, ct);
        if (id == Guid.Empty)
        {
            throw new AdminRequestException(AdminFailure.InvalidInput);
        }
        Validate(request);

        return await WriteAsync(actor, "ATTRACTION_UPDATE", async () =>
        {
            var place = await db.Attractions.SingleOrDefaultAsync(a => a.AttractionId == id, ct)
                ?? throw new NotFoundException("Place not found.");

            await RequireDistrictAsync(request.DistrictId!.Value, ct);
            var name = request.Name.Trim();
            await RequireUniqueAsync(request.DistrictId.Value, name, id, ct);

            place.DistrictId = request.DistrictId.Value;
            place.Name = name;
            place.Description = Clean(request.Description);
            place.Latitude = request.Latitude!.Value;
            place.Longitude = request.Longitude!.Value;
            place.DefaultVisitMinutes = request.DefaultVisitMinutes;
            place.HoursSource = Clean(request.HoursSource);
            await SetInterestsAsync(place.AttractionId, request.InterestIds, ct);

            return place;
        }, ct);
    }

    public async Task<AdminPlaceDto> SetStatusAsync(
        ClaimsPrincipal principal, Guid id, AdminPlaceStatusRequest request, CancellationToken ct)
    {
        var actor = await AuthorizeAsync(principal, ct);
        if (id == Guid.Empty)
        {
            throw new AdminRequestException(AdminFailure.InvalidInput);
        }
        Validate(request);
        var active = request.IsActive!.Value;

        return await WriteAsync(actor, active ? "ATTRACTION_ACTIVATE" : "ATTRACTION_DEACTIVATE", async () =>
        {
            var place = await db.Attractions.SingleOrDefaultAsync(a => a.AttractionId == id, ct)
                ?? throw new NotFoundException("Place not found.");
            place.IsActive = active;

            return place;
        }, ct);
    }

    private async Task RequireDistrictAsync(Guid districtId, CancellationToken ct)
    {
        if (!await db.Districts.AsNoTracking().AnyAsync(d => d.DistrictId == districtId && d.IsActive, ct))
        {
            throw new AdminRequestException(AdminFailure.InvalidInput);
        }
    }

    private async Task RequireUniqueAsync(Guid districtId, string name, Guid? exceptId, CancellationToken ct)
    {
        var lower = name.ToLower();
        if (await db.Attractions.AsNoTracking().AnyAsync(a =>
                a.DistrictId == districtId && a.Name.ToLower() == lower && a.AttractionId != exceptId, ct))
        {
            throw new AdminRequestException(AdminFailure.Conflict);
        }
    }

    private async Task<AdminPlaceDto> WriteAsync(
        Guid actor, string action, Func<Task<Attraction>> operation, CancellationToken ct)
    {
        Attraction? place = null;
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);

            if (db.ChangeTracker.HasChanges())
            {
                throw new InvalidOperationException("Unexpected pending database changes.");
            }

            place = await operation();

            db.AdminAuditEvents.Add(new AdminAuditEvent
            {
                ActorUserId = actor,
                Action = action,
                TargetType = Target,
                TargetId = place.AttractionId,
                CreatedAt = DateTimeOffset.UtcNow,
                CorrelationId = Guid.NewGuid().ToString("N")
            });

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            var id = place.AttractionId;
            var saved = await Projected().SingleAsync(p => p.AttractionId == id, ct);
            await FillTagsAsync([saved], ct);

            return saved;
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 1205 or 2601 or 2627 })
        {
            throw new AdminRequestException(AdminFailure.Conflict);
        }
        catch (SqlException ex) when (ex.Number is 1205 or 2601 or 2627)
        {
            throw new AdminRequestException(AdminFailure.Conflict);
        }
        finally
        {
            if (place is not null)
            {
                db.Entry(place).State = EntityState.Detached;
            }
            foreach (var link in db.ChangeTracker.Entries<AttractionInterest>().ToList())
            {
                link.State = EntityState.Detached;
            }
        }
    }
}
