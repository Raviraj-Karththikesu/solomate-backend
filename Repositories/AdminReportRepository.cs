using System.Data;
using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.DTOs.Administration;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Interfaces.Repositories;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Services.Administration;
using Solo_Mate_backend.Services.Administration.Policies;

namespace Solo_Mate_backend.Repositories;

public sealed class AdminReportRepository(AppDbContext db, AdminReportScope scope) : IAdminReportRepository
{
    public Task<bool> IsActiveAdministratorAsync(Guid administratorId, CancellationToken cancellationToken = default) =>
        db.IsEligibleAsync(administratorId, cancellationToken);

    private IQueryable<Report> Permitted(Guid actor)
    {
        // The suffix preserves exact code matching under SQL Server's padded string comparisons.
        var origins = scope.Origins.Select(o => o + "|").ToArray();
        return db.Reports.AsNoTracking().Where(r => origins.Contains(r.Origin + "|") && db.Users.Any(u =>
            u.UserId == actor && u.IsActive && u.IsEmailVerified && u.Role == UserRole.SystemAdministrator));
    }

    public async Task<PagedResult<ReportSummary>> GetReportsAsync(Guid administratorId, AdminReportListQuery filter,
        CancellationToken cancellationToken = default)
    {
        var rows = Permitted(administratorId);
        if (filter.Origin != null) rows = rows.Where(r => r.Origin == filter.Origin);
        if (filter.Category != null) rows = rows.Where(r => r.Category == filter.Category);
        if (filter.CaseStatus != null) rows = rows.Where(r => r.Status == filter.CaseStatus);
        var count = await rows.CountAsync(cancellationToken);
        var ordered = ReportListOrderingPolicy.Apply(rows, r => r.CreatedAt, r => r.ReportId, filter.Sort);
        var items = await ordered.Skip(checked((filter.Page - 1) * filter.PageSize)).Take(filter.PageSize)
            .Select(r => new ReportSummary
            {
                ReportId = r.ReportId, Category = r.Category, Origin = r.Origin,
                CaseStatus = r.Status, CreatedAt = r.CreatedAt.UtcDateTime
            }).ToListAsync(cancellationToken);
        return new PagedResult<ReportSummary> { Items = items, TotalCount = count, Page = filter.Page, PageSize = filter.PageSize };
    }

    public Task<AuthorizedReportDto?> GetReportByIdAsync(Guid administratorId, Guid reportId,
        CancellationToken cancellationToken = default) =>
        Permitted(administratorId).Where(r => r.ReportId == reportId).Select(r => new AuthorizedReportDto
        {
            ReportId = r.ReportId, Category = r.Category, Origin = r.Origin, CaseStatus = r.Status,
            CreatedAt = r.CreatedAt.UtcDateTime, Version = r.RowVersion,
            MessageId = r.MessageId,
            // What the reporter wrote in the app.
            PermittedEvidenceSummary = r.Details,
            ReporterUserId = r.ReporterId,
            ReporterName = db.Users.Where(u => u.UserId == r.ReporterId).Select(u => u.FullName).FirstOrDefault(),
            ReportedUserId = r.ReportedUserId,
            ReportedUserName = db.Users.Where(u => u.UserId == r.ReportedUserId).Select(u => u.FullName).FirstOrDefault()
        }).SingleOrDefaultAsync(cancellationToken);

    public async Task<ReportStartReviewWriteResult> StartReviewAsync(Guid administratorId, Guid reportId,
        ReportStartReviewRequest request, CancellationToken cancellationToken = default)
    {
        if (!ReportConcurrencyPolicy.IsValidVersion(request.ExpectedVersion))
            return new() { Status = ReportStartReviewWriteStatus.InvalidInput };
        var result = await TransitionAsync(administratorId, reportId, ReportStatusTransitionPolicy.Reviewing,
            request.ExpectedVersion!, null, cancellationToken);
        return new()
        {
            Status = result.Status switch
            {
                ReportDecisionWriteStatus.Success => ReportStartReviewWriteStatus.Success,
                ReportDecisionWriteStatus.NotFound => ReportStartReviewWriteStatus.NotFound,
                ReportDecisionWriteStatus.Forbidden => ReportStartReviewWriteStatus.Forbidden,
                ReportDecisionWriteStatus.ConcurrencyConflict => ReportStartReviewWriteStatus.ConcurrencyConflict,
                _ => ReportStartReviewWriteStatus.InvalidTransition
            },
            Report = result.Version == null ? null : new ReportStartReviewDto { ReportId = reportId, Version = result.Version }
        };
    }

    public async Task<ReportDecisionWriteResult> ApplyDecisionAsync(Guid administratorId, Guid reportId,
        ReportDecisionRequest request, CancellationToken cancellationToken = default)
    {
        if (!ReportStatusTransitionPolicy.IsFinalStatus(request.Decision) || string.IsNullOrWhiteSpace(request.Reason)
            || request.Reason.Length > 1000 || !ReportConcurrencyPolicy.IsValidVersion(request.ExpectedVersion))
            return new() { Status = ReportDecisionWriteStatus.InvalidTransition };
        var result = await TransitionAsync(administratorId, reportId, request.Decision, request.ExpectedVersion!,
            request.Reason.Trim(), cancellationToken);
        return new() { Status = result.Status, Decision = result.Decision };
    }

    private sealed record Mutation(ReportDecisionWriteStatus Status, byte[]? Version = null, DecisionDto? Decision = null);

    private async Task<Mutation> TransitionAsync(Guid actor, Guid id, string next, byte[] expected, string? reason,
        CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        if (!await db.IsEligibleAsync(actor, ct)) return new(ReportDecisionWriteStatus.Forbidden);

        // Competing reviewers serialize on this report; the actor eligibility read remains locked until commit.
        var report = await db.Reports.FromSqlInterpolated(
            $"SELECT [Origin], [Status], [RowVersion] FROM [dbo].[Reports] WITH (UPDLOCK) WHERE [ReportId] = {id}")
            .Select(r => new { r.Origin, r.Status, r.RowVersion }).SingleOrDefaultAsync(ct);
        if (report == null || !scope.Origins.Contains(report.Origin)) return new(ReportDecisionWriteStatus.NotFound);
        if (!ReportConcurrencyPolicy.VersionsMatch(report.RowVersion, expected)) return new(ReportDecisionWriteStatus.ConcurrencyConflict);
        if (!ReportStatusTransitionPolicy.CanTransition(report.Status, next)) return new(ReportDecisionWriteStatus.InvalidTransition);

        var now = DateTimeOffset.UtcNow;
        var row = db.Reports.Where(r => r.ReportId == id && r.RowVersion == expected && r.Status == report.Status);
        if (await row.ExecuteUpdateAsync(s => s.SetProperty(r => r.Status, next).SetProperty(r => r.UpdatedAtUtc, now), ct) != 1)
            return new(ReportDecisionWriteStatus.ConcurrencyConflict);

        var audit = new AdminAuditEvent
        {
            ActorUserId = actor, TargetType = AdminAuditService.ReportTarget, TargetId = id, CreatedAt = now,
            Action = next switch
            {
                ReportStatusTransitionPolicy.Reviewing => AdminAuditService.StartReview,
                ReportStatusTransitionPolicy.Resolved => AdminAuditService.Resolve,
                _ => AdminAuditService.Dismiss
            }
        };
        var decision = reason == null ? null : new ReportDecision
        {
            ReportId = id, AdminUserId = actor, Decision = next, Reason = reason, CreatedAt = now
        };
        try
        {
            db.AdminAuditEvents.Add(audit);
            if (decision != null) db.ReportDecisions.Add(decision);
            await db.SaveChangesAsync(ct);
            var version = await db.Reports.Where(r => r.ReportId == id).Select(r => r.RowVersion).SingleAsync(ct);
            await tx.CommitAsync(ct);
            return new(ReportDecisionWriteStatus.Success, version, decision == null ? null : new DecisionDto
            {
                DecisionId = decision.DecisionId, ReportId = id, Decision = next, CaseStatus = next,
                DecidedAt = now.UtcDateTime, Version = version
            });
        }
        finally
        {
            db.Entry(audit).State = EntityState.Detached;
            if (decision != null) db.Entry(decision).State = EntityState.Detached;
        }
    }
}
