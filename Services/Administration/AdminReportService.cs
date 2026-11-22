using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Solo_Mate_backend.DTOs.Administration;
using Solo_Mate_backend.Exceptions;
using Solo_Mate_backend.Interfaces.Repositories;
using Solo_Mate_backend.Interfaces.Services;
using Solo_Mate_backend.Services.Administration.Policies;

namespace Solo_Mate_backend.Services.Administration;

public sealed class AdminReportService(IAdminReportRepository repository) : IAdminReportService
{
    private readonly ReportAuthorizationPolicy authorization = new(repository);

    private async Task<Guid> AuthorizeAsync(ClaimsPrincipal principal, CancellationToken ct) =>
        await authorization.ResolveAdministratorIdAsync(principal, ct) ?? throw new AdminRequestException(AdminFailure.Forbidden);

    private static void Validate(object request)
    {
        if (!Validator.TryValidateObject(request, new ValidationContext(request), null, validateAllProperties: true))
            throw new AdminRequestException(AdminFailure.InvalidInput);
    }

    private static void ValidateId(Guid id)
    {
        if (id == Guid.Empty) throw new AdminRequestException(AdminFailure.InvalidInput);
    }

    public async Task<PagedResult<ReportSummary>> GetReportsAsync(ClaimsPrincipal principal, AdminReportListQuery filter,
        CancellationToken cancellationToken = default)
    {
        var actor = await AuthorizeAsync(principal, cancellationToken);
        Validate(filter);
        return await repository.GetReportsAsync(actor, filter, cancellationToken);
    }

    public async Task<AuthorizedReportDto> GetReportByIdAsync(ClaimsPrincipal principal, Guid reportId,
        CancellationToken cancellationToken = default)
    {
        var actor = await AuthorizeAsync(principal, cancellationToken);
        ValidateId(reportId);
        return await repository.GetReportByIdAsync(actor, reportId, cancellationToken)
            ?? throw new NotFoundException("Report not found.");
    }

    public async Task<ReportStartReviewDto> StartReviewAsync(ClaimsPrincipal principal, Guid reportId,
        ReportStartReviewRequest request, CancellationToken cancellationToken = default)
    {
        var actor = await AuthorizeAsync(principal, cancellationToken);
        ValidateId(reportId);
        Validate(request);
        var result = await repository.StartReviewAsync(actor, reportId, request, cancellationToken);
        return result.Status switch
        {
            ReportStartReviewWriteStatus.Success => result.Report!,
            ReportStartReviewWriteStatus.NotFound => throw new NotFoundException("Report not found."),
            ReportStartReviewWriteStatus.Forbidden => throw new AdminRequestException(AdminFailure.Forbidden),
            ReportStartReviewWriteStatus.InvalidInput => throw new AdminRequestException(AdminFailure.InvalidInput),
            _ => throw new AdminRequestException(AdminFailure.Conflict)
        };
    }

    public async Task<DecisionDto> ApplyDecisionAsync(ClaimsPrincipal principal, Guid reportId, ReportDecisionRequest request,
        CancellationToken cancellationToken = default)
    {
        var actor = await AuthorizeAsync(principal, cancellationToken);
        ValidateId(reportId);
        Validate(request);
        var result = await repository.ApplyDecisionAsync(actor, reportId, request, cancellationToken);
        return result.Status switch
        {
            ReportDecisionWriteStatus.Success => result.Decision!,
            ReportDecisionWriteStatus.NotFound => throw new NotFoundException("Report not found."),
            ReportDecisionWriteStatus.Forbidden => throw new AdminRequestException(AdminFailure.Forbidden),
            _ => throw new AdminRequestException(AdminFailure.Conflict)
        };
    }
}
