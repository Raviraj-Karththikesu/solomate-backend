using System;
using System.Threading;
using System.Threading.Tasks;

namespace Solo_Mate_backend.Interfaces.Repositories.ConnectMe;

public interface ITravelerReportRepository
{
    Task<bool> TravelerExistsAsync(
        Guid travelerId,
        CancellationToken cancellationToken = default);

    Task<bool> IsActiveTravelerAsync(
        Guid travelerId,
        CancellationToken cancellationToken = default);

    Task<bool> CanAccessEvidenceMessageAsync(
        Guid reporterId,
        Guid reportedUserId,
        Guid messageId,
        CancellationToken cancellationToken = default);

    Task<bool> ReportExistsAsync(
        Guid reportId,
        CancellationToken cancellationToken = default);

    Task<bool> IsReportOwnerAsync(
        Guid reportId,
        Guid reporterId,
        CancellationToken cancellationToken = default);
}