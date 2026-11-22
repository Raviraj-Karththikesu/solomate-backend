using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Solo_Mate_backend.DTOs.TripPlanning;
using Solo_Mate_backend.Interfaces.Repositories;
using Solo_Mate_backend.Interfaces.Services;

namespace Solo_Mate_backend.Services.TripPlanning;

public sealed record TripLifecyclePolicy(
    bool AllowCancelInProgress,
    IReadOnlyCollection<string> DeletableStatuses)
{
    public bool CanExecute(
        string currentStatus,
        TripLifecycleOperation operation)
    {
        return operation switch
        {
            TripLifecycleOperation.Start =>
                currentStatus == "Saved",

            TripLifecycleOperation.Complete =>
                currentStatus == "InProgress",

            TripLifecycleOperation.Cancel =>
                currentStatus == "Draft" ||
                currentStatus == "Saved" ||
                (currentStatus == "InProgress" &&
                 AllowCancelInProgress),

            TripLifecycleOperation.Delete =>
                DeletableStatuses.Contains(
                    currentStatus,
                    StringComparer.Ordinal),

            _ => false
        };
    }
}

public sealed class TripLifecycleService
    : ITripLifecycleService
{
    private readonly ITripLifecycleRepository
        _repository;

    public TripLifecycleService(
        ITripLifecycleRepository repository)
    {
        _repository = repository;
    }

    public Task<TripWriteResult> ExecuteAsync(
        Guid userId,
        Guid tripId,
        TripLifecycleOperation operation,
        TripLifecycleRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        cancellationToken.ThrowIfCancellationRequested();

        if (userId == Guid.Empty)
        {
            throw new ValidationException(
                "A valid traveler identifier is required.");
        }

        if (tripId == Guid.Empty)
        {
            throw new ValidationException(
                "TripId must not be empty.");
        }

        if (!Enum.IsDefined(operation))
        {
            throw new ValidationException(
                "Invalid trip lifecycle operation.");
        }

        Validator.ValidateObject(
            request,
            new ValidationContext(request),
            validateAllProperties: true);

        if (request.RowVersion is null ||
            request.RowVersion.Length != 8)
        {
            throw new ValidationException(
                "RowVersion must contain exactly 8 bytes.");
        }

        return _repository.ExecuteAsync(
            userId,
            tripId,
            operation,
            request.RowVersion.ToArray(),
            cancellationToken);
    }
}