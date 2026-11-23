using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.DTOs.Administration;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Interfaces.Repositories;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Services.Administration;

namespace Solo_Mate_backend.Repositories;

public sealed class AdminAuditRepository(AppDbContext db) : IAdminAccountAuditRepository
{
    public void Stage(AdminAuditEvent audit) => db.AdminAuditEvents.Add(audit);

    public Task<bool> HasSuspensionAsync(AccountRestriction restriction, string correlation, CancellationToken ct) =>
        db.AdminAuditEvents.AnyAsync(e => e.Action == AccountStatusPolicy.Suspended &&
            e.TargetType == AccountStatusPolicy.UserTarget && e.TargetId == restriction.UserId &&
            e.ActorUserId == restriction.AdminUserId && e.CreatedAt == restriction.CreatedAt &&
            e.CorrelationId == correlation, ct);

    public Task<bool> IsActiveAdministratorAsync(Guid userId, CancellationToken cancellationToken = default) =>
        db.IsEligibleAsync(userId, cancellationToken);

    public async Task<(IReadOnlyList<AuditEventDto> Items, int TotalCount)> GetAuditEventsAsync(
        AdminAuditListQuery query, CancellationToken cancellationToken = default)
    {
        var rows = db.AdminAuditEvents.AsNoTracking();
        if (query.ActorUserId.HasValue) rows = rows.Where(e => e.ActorUserId == query.ActorUserId);
        if (query.TargetId.HasValue) rows = rows.Where(e => e.TargetId == query.TargetId);
        if (query.TargetType != null) rows = rows.Where(e => e.TargetType == query.TargetType);
        if (query.Action != null) rows = rows.Where(e => e.Action == query.Action);
        if (query.FromUtc.HasValue) rows = rows.Where(e => e.CreatedAt >= query.FromUtc);
        if (query.ToUtc.HasValue) rows = rows.Where(e => e.CreatedAt <= query.ToUtc);
        var count = await rows.CountAsync(cancellationToken);
        var desc = query.SortDirection == "desc";
        var ordered = query.SortBy switch
        {
            "Action" => desc ? rows.OrderByDescending(e => e.Action) : rows.OrderBy(e => e.Action),
            "TargetType" => desc ? rows.OrderByDescending(e => e.TargetType) : rows.OrderBy(e => e.TargetType),
            _ => desc ? rows.OrderByDescending(e => e.CreatedAt) : rows.OrderBy(e => e.CreatedAt)
        };
        var items = await ordered.ThenBy(e => e.AuditId).Skip(checked((query.Page - 1) * query.PageSize))
            .Take(query.PageSize).Select(e => new AuditEventDto
            {
                AuditId = e.AuditId, ActorUserId = e.ActorUserId, Action = e.Action,
                TargetType = e.TargetType, TargetId = e.TargetId, CreatedAt = e.CreatedAt
            }).ToListAsync(cancellationToken);
        return (items, count);
    }
}
