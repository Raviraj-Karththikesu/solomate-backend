
using Solo_Mate_backend.DTOs.Administration;

namespace Solo_Mate_backend.Interfaces.Repositories;

public interface IAdminReportRepository
{
    Task<bool> IsActiveAdministratorAsync(
        Guid administratorId,
        CancellationToken cancellationToken = default);

    Task<PagedResult<ReportSummary>> GetReportsAsync(
        Guid administratorId,
        AdminReportListQuery filter,
        CancellationToken cancellationToken = default);

    Task<AuthorizedReportDto?> GetReportByIdAsync(
        Guid administratorId,
        Guid reportId,
        CancellationToken cancellationToken = default);

    Task<ReportDecisionWriteResult> ApplyDecisionAsync(
        Guid administratorId,
        Guid reportId,
        ReportDecisionRequest request,
        CancellationToken cancellationToken = default);
}

public enum ReportDecisionWriteStatus
{
    Success,
    NotFound,
    Forbidden,
    ConcurrencyConflict,
    InvalidTransition
}

public sealed class ReportDecisionWriteResult
{
    public required ReportDecisionWriteStatus Status
    {
        get;
        init;
    }

    public DecisionDto? Decision { get; init; }
}
