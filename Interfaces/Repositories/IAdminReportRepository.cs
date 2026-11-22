using Solo_Mate_backend.DTOs.Administration;

namespace Solo_Mate_backend.Interfaces.Repositories;

public interface IAdminReportRepository
{
    Task<bool> IsActiveAdministratorAsync(
        Guid administratorId,
        CancellationToken cancellationToken = default);

    // Apply the deterministic ordering before Skip/Take.
    Task<PagedResult<ReportSummary>> GetReportsAsync(
        Guid administratorId,
        AdminReportListQuery filter,
        CancellationToken cancellationToken = default);

    Task<AuthorizedReportDto?> GetReportByIdAsync(
        Guid administratorId,
        Guid reportId,
        CancellationToken cancellationToken = default);

    // Runtime integration must recheck active admin, ExpectedVersion, and Open
    // state and atomically persist Reviewing plus the approved audit event.
    // No terminal ReportDecision is created by starting a review.
    Task<ReportStartReviewWriteResult> StartReviewAsync(
        Guid administratorId,
        Guid reportId,
        ReportStartReviewRequest request,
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

public enum ReportStartReviewWriteStatus
{
    Success,
    NotFound,
    Forbidden,
    ConcurrencyConflict,
    InvalidTransition,
    InvalidInput
}

public sealed class ReportStartReviewWriteResult
{
    public required ReportStartReviewWriteStatus Status { get; init; }

    // On success, contains the newly persisted version. Otherwise null.
    public ReportStartReviewDto? Report { get; init; }
}
