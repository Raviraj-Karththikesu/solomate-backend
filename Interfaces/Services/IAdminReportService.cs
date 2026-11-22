using System.Security.Claims;
using Solo_Mate_backend.DTOs.Administration;

namespace Solo_Mate_backend.Interfaces.Services;

public interface IAdminReportService
{
    Task<PagedResult<ReportSummary>> GetReportsAsync(
        ClaimsPrincipal principal,
        AdminReportListQuery filter,
        CancellationToken cancellationToken = default);

    Task<AuthorizedReportDto> GetReportByIdAsync(
        ClaimsPrincipal principal,
        Guid reportId,
        CancellationToken cancellationToken = default);

    // Proposed POST /api/v1/admin/reports/{reportId}/start-review.
    // Validate principal and request before mutation; stale/invalid transition: 409.
    // Invalid input: 400. Runtime integration is not enabled.
    Task<ReportStartReviewDto> StartReviewAsync(
        ClaimsPrincipal principal,
        Guid reportId,
        ReportStartReviewRequest request,
        CancellationToken cancellationToken = default);

    Task<DecisionDto> ApplyDecisionAsync(
        ClaimsPrincipal principal,
        Guid reportId,
        ReportDecisionRequest request,
        CancellationToken cancellationToken = default);
}
