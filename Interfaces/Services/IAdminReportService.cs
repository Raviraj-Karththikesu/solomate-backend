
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

    Task<DecisionDto> ApplyDecisionAsync(
        ClaimsPrincipal principal,
        Guid reportId,
        ReportDecisionRequest request,
        CancellationToken cancellationToken = default);
}
