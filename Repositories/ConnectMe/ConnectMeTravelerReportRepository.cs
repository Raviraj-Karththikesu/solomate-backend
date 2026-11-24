using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Interfaces.Repositories.ConnectMe;
using Solo_Mate_backend.Repositories.ConnectMe.Transactions;
using Solo_Mate_backend.DTOs.ConnectMe;
using Solo_Mate_backend.Services.ConnectMe.Policies;
using Solo_Mate_backend.Services.ConnectMe.Validation;

namespace Solo_Mate_backend.Repositories.ConnectMe;

public sealed class ConnectMeTravelerReportRepository
    : ITravelerReportRepository
{
    private readonly AppDbContext _db;
    private readonly ConnectMeCoreRepository _core;
    private readonly ConnectMeHistoricalVisibilityRepository _historical;
    private readonly ConnectMeTransactionExecutor _transaction;

    public ConnectMeTravelerReportRepository(AppDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _core = new ConnectMeCoreRepository(db);
        _historical = new ConnectMeHistoricalVisibilityRepository(db);
        _transaction = new ConnectMeTransactionExecutor(db);
    }

    public Task<bool> TravelerExistsAsync(
        Guid travelerId,
        CancellationToken cancellationToken = default)
    {
        ConnectMeValidator.ValidateId(
            travelerId, nameof(travelerId));

        return _db.Users.AsNoTracking().AnyAsync(
            user => user.UserId == travelerId &&
                    user.Role == UserRole.Traveler,
            cancellationToken);
    }

    public Task<bool> IsActiveTravelerAsync(
        Guid travelerId,
        CancellationToken cancellationToken = default)
    {
        return _core.IsActiveTravelerAsync(
            travelerId, cancellationToken);
    }

    public async Task<bool> CanAccessEvidenceMessageAsync(
        Guid reporterId,
        Guid reportedUserId,
        Guid messageId,
        CancellationToken cancellationToken = default)
    {
        ConnectMeValidator.ValidateDifferentUsers(
            reporterId, reportedUserId);

        ConnectMeValidator.ValidateId(
            messageId, nameof(messageId));

        var pair = CanonicalTravelerPair.Order(
            reporterId, reportedUserId);

        if (!await _historical.CanReadHistoricalMessageAsync(
                reporterId, messageId, cancellationToken))
        {
            return false;
        }

        return await _db.Messages.AsNoTracking()
            .AnyAsync(message =>
                message.MessageId == messageId &&
                message.SenderId == reportedUserId &&
                message.DeletedForEveryoneAt == null &&
                _db.Connections.Any(connection =>
                    connection.ConnectionId == message.ConnectionId &&
                    connection.UserLowId == pair.UserLowId &&
                    connection.UserHighId == pair.UserHighId),
                cancellationToken);
    }

    public Task<bool> ReportExistsAsync(
        Guid reportId,
        CancellationToken cancellationToken = default)
    {
        ConnectMeValidator.ValidateId(
            reportId, nameof(reportId));

        return _db.Reports.AsNoTracking()
            .AnyAsync(report => report.ReportId == reportId,
                cancellationToken);
    }

    public Task<bool> IsReportOwnerAsync(
        Guid reportId,
        Guid reporterId,
        CancellationToken cancellationToken = default)
    {
        ConnectMeValidator.ValidateId(
            reportId, nameof(reportId));

        ConnectMeValidator.ValidateId(
            reporterId, nameof(reporterId));

        return _db.Reports.AsNoTracking()
            .AnyAsync(report =>
                report.ReportId == reportId &&
                report.ReporterId == reporterId &&
                _db.Users.Any(user =>
                    user.UserId == reporterId &&
                    user.IsActive &&
                    user.Role == UserRole.Traveler &&
                    !_db.AccountRestrictions.Any(
                        restriction =>
                            restriction.UserId == reporterId &&
                            restriction.EndedAt == null)),
                cancellationToken);
    }

    public Task<ReportTravelerResponseDto> CreateAsync(
        Guid reporterId,
        ReportTravelerRequestDto request,
        CancellationToken cancellationToken = default)
    {
        TravelerReportValidator.ValidateReport(
            reporterId, request);

        Guid targetId = request.TravelerId!.Value;
        Guid? messageId = request.MessageId;
        string category = request.Category.Trim();

        string? details =
            string.IsNullOrWhiteSpace(request.Description)
                ? null
                : request.Description.Trim();

        return _transaction.ExecuteAsync(async ct =>
        {
            var policy = new TravelerReportPolicy(this);

            await policy.ValidateReportAccessAsync(
                reporterId,
                targetId,
                messageId,
                ct);

            var now = DateTimeOffset.UtcNow;

            var report = new Report
            {
                ReportId = Guid.NewGuid(),
                ReporterId = reporterId,
                ReportedUserId = targetId,
                MessageId = messageId,
                Origin = "ConnectMe",
                Category = category,
                Details = details,
                Status = "Open",
                CreatedAt = now,
                UpdatedAtUtc = now
            };

            _db.Reports.Add(report);

            return new ReportTravelerResponseDto
            {
                ReportId = report.ReportId,
                Status = report.Status,
                CreatedAt = now.UtcDateTime
            };
        }, cancellationToken);
    }
}