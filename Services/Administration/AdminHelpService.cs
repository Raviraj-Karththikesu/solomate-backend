using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.DTOs.Administration;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Exceptions;
using Solo_Mate_backend.Interfaces.Repositories;
using Solo_Mate_backend.Repositories;

namespace Solo_Mate_backend.Services.Administration;

/// <summary>A person on a help request as the admin Help Me monitor shows them.</summary>
public sealed class AdminHelpPersonDto
{
    public Guid UserId { get; init; }
    public string Name { get; init; } = string.Empty;
}

/// <summary>One help request on the admin Help Me monitor (read-only).</summary>
public sealed class AdminHelpRequestDto
{
    public Guid RequestId { get; init; }
    public string Status { get; init; } = string.Empty;
    public bool IsActive { get; init; }
    public string Category { get; init; } = string.Empty;
    public string Urgency { get; init; } = string.Empty;
    public string Details { get; init; } = string.Empty;
    public AdminHelpPersonDto Requester { get; init; } = new();
    public AdminHelpPersonDto? Helper { get; init; }
    public string? AssignmentStatus { get; init; }
    public int MatchingRound { get; init; }
    public int PendingOffers { get; init; }
    public string? LocationLabel { get; init; }

    /// <summary>Only while the requester is sharing their location.</summary>
    public decimal? Latitude { get; init; }

    /// <summary>Only while the requester is sharing their location.</summary>
    public decimal? Longitude { get; init; }

    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset UpdatedAt { get; init; }
    public DateTimeOffset? CompletedAt { get; init; }
    public DateTimeOffset? CancelledAt { get; init; }
}

public sealed class AdminHelpEventDto
{
    public DateTimeOffset OccurredAt { get; init; }
    public string Action { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public string? Reason { get; init; }
}

public sealed class AdminHelpOfferDto
{
    public AdminHelpPersonDto Helper { get; init; } = new();
    public string Status { get; init; } = string.Empty;
    public int MatchingRound { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset? RespondedAt { get; init; }
}

public sealed class AdminHelpRequestDetailDto
{
    public AdminHelpRequestDto Request { get; init; } = new();
    public IReadOnlyList<AdminHelpEventDto> Events { get; init; } = [];
    public IReadOnlyList<AdminHelpOfferDto> Offers { get; init; } = [];
}

public sealed class AdminHelpQuery
{
    /// <summary>"active" (default), "closed" or "all".</summary>
    [RegularExpression("^(active|closed|all)$")]
    public string State { get; init; } = "active";

    [Range(1, int.MaxValue)]
    public int Page { get; init; } = 1;

    [Range(1, 100)]
    public int PageSize { get; init; } = 50;
}

public interface IAdminHelpService
{
    Task<PagedResult<AdminHelpRequestDto>> ListAsync(ClaimsPrincipal principal, AdminHelpQuery query, CancellationToken ct);

    Task<AdminHelpRequestDetailDto> GetAsync(ClaimsPrincipal principal, Guid id, CancellationToken ct);
}

/// <summary>
/// Read-only Help Me monitor for system administrators. It never changes a help
/// request: cancellation and completion stay with the requester and helper and
/// their existing lifecycle rules.
/// </summary>
public sealed class AdminHelpService(AppDbContext db, IAdminAuditRepository eligibility) : IAdminHelpService
{
    internal static readonly HelpRequestStatus[] ActiveStatuses =
    [
        HelpRequestStatus.Searching, HelpRequestStatus.WaitingAcceptance, HelpRequestStatus.Accepted,
        HelpRequestStatus.OnTheWay, HelpRequestStatus.Arrived
    ];

    private async Task AuthorizeAsync(ClaimsPrincipal principal, CancellationToken ct)
    {
        var actor = await Policies.AdminAuditAuthorizationPolicy
            .ResolveAuthorizedAdministratorAsync(principal, eligibility, ct)
            ?? throw new AdminRequestException(AdminFailure.Forbidden);

        if (!await db.IsEligibleAsync(actor, ct))
        {
            throw new AdminRequestException(AdminFailure.Forbidden);
        }
    }

    public async Task<PagedResult<AdminHelpRequestDto>> ListAsync(
        ClaimsPrincipal principal, AdminHelpQuery query, CancellationToken ct)
    {
        await AuthorizeAsync(principal, ct);
        if (!Validator.TryValidateObject(query, new ValidationContext(query), null, true))
        {
            throw new AdminRequestException(AdminFailure.InvalidInput);
        }

        var rows = db.HelpRequests.AsNoTracking();
        rows = query.State switch
        {
            "active" => rows.Where(r => ActiveStatuses.Contains(r.Status)),
            "closed" => rows.Where(r => !ActiveStatuses.Contains(r.Status)),
            _ => rows
        };

        var count = await rows.CountAsync(ct);
        var page = await rows
            .OrderByDescending(r => r.CreatedAt)
            .ThenBy(r => r.Id)
            .Skip(checked((query.Page - 1) * query.PageSize))
            .Take(query.PageSize)
            .ToListAsync(ct);

        return new PagedResult<AdminHelpRequestDto>
        {
            Items = await DescribeAsync(page, ct),
            TotalCount = count,
            Page = query.Page,
            PageSize = query.PageSize
        };
    }

    public async Task<AdminHelpRequestDetailDto> GetAsync(ClaimsPrincipal principal, Guid id, CancellationToken ct)
    {
        await AuthorizeAsync(principal, ct);
        if (id == Guid.Empty)
        {
            throw new AdminRequestException(AdminFailure.InvalidInput);
        }

        var request = await db.HelpRequests.AsNoTracking().SingleOrDefaultAsync(r => r.Id == id, ct)
            ?? throw new NotFoundException("Help request not found.");

        var events = await db.HelpStatusHistories.AsNoTracking()
            .Where(h => h.HelpRequestId == id)
            .OrderBy(h => h.OccurredAt)
            .Select(h => new { h.OccurredAt, h.ActionCode, h.NewRequestStatus, h.Reason })
            .ToListAsync(ct);
        var offers = await db.HelpOffers.AsNoTracking()
            .Where(o => o.HelpRequestId == id)
            .OrderBy(o => o.CreatedAt)
            .ToListAsync(ct);
        var names = await NamesAsync(offers.Select(o => o.HelperUserId), ct);

        return new AdminHelpRequestDetailDto
        {
            Request = (await DescribeAsync([request], ct))[0],
            Events = events.Select(e => new AdminHelpEventDto
            {
                OccurredAt = e.OccurredAt,
                Action = e.ActionCode,
                Status = e.NewRequestStatus.ToString(),
                Reason = e.Reason
            }).ToList(),
            Offers = offers.Select(o => new AdminHelpOfferDto
            {
                Helper = Person(o.HelperUserId, names),
                Status = o.Status.ToString(),
                MatchingRound = o.MatchingRound,
                CreatedAt = o.CreatedAt,
                RespondedAt = o.RespondedAt
            }).ToList()
        };
    }

    private async Task<List<AdminHelpRequestDto>> DescribeAsync(
        IReadOnlyList<Models.HelpRequest> requests, CancellationToken ct)
    {
        var ids = requests.Select(r => r.Id).ToArray();
        var assignments = await db.HelpAssignments.AsNoTracking()
            .Where(a => ids.Contains(a.HelpRequestId))
            .OrderByDescending(a => a.AssignedAt)
            .ToListAsync(ct);
        var pending = await db.HelpOffers.AsNoTracking()
            .Where(o => ids.Contains(o.HelpRequestId) && o.Status == HelpOfferStatus.Pending)
            .GroupBy(o => o.HelpRequestId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, ct);
        var latest = assignments
            .GroupBy(a => a.HelpRequestId)
            .ToDictionary(g => g.Key, g => g.First());
        var names = await NamesAsync(
            requests.Select(r => r.RequesterUserId).Concat(latest.Values.Select(a => a.HelperUserId)), ct);

        return requests.Select(r =>
        {
            latest.TryGetValue(r.Id, out var assignment);
            var sharing = r.IsLocationSharingActive && ActiveStatuses.Contains(r.Status);

            return new AdminHelpRequestDto
            {
                RequestId = r.Id,
                Status = r.Status.ToString(),
                IsActive = ActiveStatuses.Contains(r.Status),
                Category = r.CategoryCode,
                Urgency = r.UrgencyCode,
                Details = r.Details,
                Requester = Person(r.RequesterUserId, names),
                Helper = assignment is null ? null : Person(assignment.HelperUserId, names),
                AssignmentStatus = assignment?.Status.ToString(),
                MatchingRound = r.MatchingRound,
                PendingOffers = pending.GetValueOrDefault(r.Id),
                LocationLabel = r.LocationLabel,
                Latitude = sharing ? r.Latitude : null,
                Longitude = sharing ? r.Longitude : null,
                CreatedAt = r.CreatedAt,
                UpdatedAt = r.UpdatedAt,
                CompletedAt = r.CompletedAt,
                CancelledAt = r.CancelledAt
            };
        }).ToList();
    }

    private async Task<Dictionary<Guid, string>> NamesAsync(IEnumerable<Guid> userIds, CancellationToken ct)
    {
        var ids = userIds.Distinct().ToArray();
        var users = await db.Users.AsNoTracking()
            .Where(u => ids.Contains(u.UserId))
            .Select(u => new { u.UserId, u.FullName })
            .ToListAsync(ct);
        var profiles = await db.Profiles.AsNoTracking()
            .Where(p => ids.Contains(p.UserId))
            .Select(p => new { p.UserId, p.DisplayName })
            .ToDictionaryAsync(p => p.UserId, p => p.DisplayName, ct);

        return users.ToDictionary(
            u => u.UserId,
            u => profiles.TryGetValue(u.UserId, out var shown) && !string.IsNullOrWhiteSpace(shown)
                ? shown
                : u.FullName);
    }

    private static AdminHelpPersonDto Person(Guid id, IReadOnlyDictionary<Guid, string> names) =>
        new() { UserId = id, Name = names.GetValueOrDefault(id) ?? "Unknown user" };
}
