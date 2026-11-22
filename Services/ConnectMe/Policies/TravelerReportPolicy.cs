using System;
using System.ComponentModel.DataAnnotations;
using System.Threading;
using System.Threading.Tasks;
using Solo_Mate_backend.Interfaces.Repositories.ConnectMe;

namespace Solo_Mate_backend.Services.ConnectMe.Policies;

public sealed class TravelerReportPolicy
{
    private readonly ITravelerReportRepository _repository;

    public TravelerReportPolicy(
        ITravelerReportRepository repository)
    {
        _repository = repository
            ?? throw new ArgumentNullException(
                nameof(repository));
    }

    public async Task ValidateReportAccessAsync(
        Guid reporterId,
        Guid reportedUserId,
        Guid? evidenceMessageId,
        CancellationToken cancellationToken = default)
    {
        if (reporterId == Guid.Empty ||
            reportedUserId == Guid.Empty)
        {
            throw new ValidationException(
                "Valid traveler IDs are required.");
        }

        if (reporterId == reportedUserId)
        {
            throw new ValidationException(
                "You cannot report your own account.");
        }

        if (!await _repository.IsActiveTravelerAsync(
            reporterId, cancellationToken))
        {
            throw new UnauthorizedAccessException(
                "An active traveler account is required.");
        }

        if (!await _repository.TravelerExistsAsync(
            reportedUserId, cancellationToken))
        {
            throw new ValidationException(
                "The reported traveler is unavailable.");
        }

        if (evidenceMessageId.HasValue)
        {
            if (evidenceMessageId.Value == Guid.Empty)
            {
                throw new ValidationException(
                    "Invalid evidence message ID.");
            }

            bool canAccessEvidence =
                await _repository.CanAccessEvidenceMessageAsync(
                    reporterId,
                    reportedUserId,
                    evidenceMessageId.Value,
                    cancellationToken);

            if (!canAccessEvidence)
            {
                throw new ValidationException(
                    "The selected evidence is unavailable.");
            }
        }
    }

    public async Task ValidateReportOwnershipAsync(
        Guid currentUserId,
        Guid reportId,
        CancellationToken cancellationToken = default)
    {
        if (currentUserId == Guid.Empty ||
            reportId == Guid.Empty)
        {
            throw new ValidationException(
                "Valid user and report IDs are required.");
        }

        if (!await _repository.IsActiveTravelerAsync(
            currentUserId, cancellationToken))
        {
            throw new UnauthorizedAccessException(
                "An active traveler account is required.");
        }

        if (!await _repository.IsReportOwnerAsync(
            reportId,
            currentUserId,
            cancellationToken))
        {
            throw new UnauthorizedAccessException(
                "Report access denied.");
        }
    }
}