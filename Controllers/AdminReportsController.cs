using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Solo_Mate_backend.Controllers.Administration;
using Solo_Mate_backend.DTOs.Administration;
using Solo_Mate_backend.Interfaces.Services;
using Solo_Mate_backend.Services.Authentication;

namespace Solo_Mate_backend.Controllers;

[NonController, ApiController, AdminError]
[Route("api/v1/admin/reports")]
[Authorize(Roles = AuthConstants.Roles.SystemAdministrator)]
public sealed class AdminReportsController(IAdminReportService service) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<ReportSummary>> List([FromQuery] AdminReportListQuery query, CancellationToken ct) =>
        service.GetReportsAsync(User, query, ct);

    [HttpGet("{reportId:guid}")]
    public Task<AuthorizedReportDto> Detail(Guid reportId, CancellationToken ct) =>
        service.GetReportByIdAsync(User, reportId, ct);

    [HttpPost("{reportId:guid}/start-review")]
    public Task<ReportStartReviewDto> StartReview(Guid reportId, [FromBody] ReportStartReviewRequest request,
        CancellationToken ct) => service.StartReviewAsync(User, reportId, request, ct);

    [HttpPost("{reportId:guid}/decisions")]
    public Task<DecisionDto> Decide(Guid reportId, [FromBody] ReportDecisionRequest request, CancellationToken ct) =>
        service.ApplyDecisionAsync(User, reportId, request, ct);
}
