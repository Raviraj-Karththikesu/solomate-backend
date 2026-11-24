using System.ComponentModel.DataAnnotations;
using Solo_Mate_backend.DTOs.ConnectMe;
using Solo_Mate_backend.Repositories.ConnectMe.Transactions;
using Solo_Mate_backend.Services.ConnectMe.Validation;

namespace Solo_Mate_backend.Services.ConnectMe;

/// <summary>
/// Application-level composition of the approved
/// directional block and unblock lifecycle.
///
/// Authenticated actor identifiers must originate
/// exclusively from trusted server authentication context.
///
/// Persistence, transaction ownership, account eligibility
/// and concurrent state validation remain the responsibility
/// of the transactional repository.
///
/// No HTTP activation, notification publication or
/// SignalR delivery occurs in this service.
/// </summary>
public sealed class ConnectMeBlockApplicationService
{
    private readonly ConnectMeBlockLifecycleRepository _repository;

    public ConnectMeBlockApplicationService(
        ConnectMeBlockLifecycleRepository repository)
    {
        _repository = repository ??
            throw new ArgumentNullException(nameof(repository));
    }

    public Task BlockTravelerAsync(
        Guid actorId,
        BlockTravelerRequestDto request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        ConnectMeValidator.ValidateId(
            actorId, nameof(actorId));

        if (!request.TravelerId.HasValue)
        {
            throw new ValidationException(
                "A valid traveler identifier is required.");
        }

        Guid travelerId = request.TravelerId.Value;

        ConnectMeValidator.ValidateDifferentUsers(
            actorId, travelerId);

        cancellationToken.ThrowIfCancellationRequested();

        return _repository.BlockTravelerAsync(
            actorId,
            travelerId,
            cancellationToken);
    }

    public Task UnblockTravelerAsync(
        Guid actorId,
        Guid travelerId,
        CancellationToken cancellationToken = default)
    {
        ConnectMeValidator.ValidateDifferentUsers(
            actorId, travelerId);

        cancellationToken.ThrowIfCancellationRequested();

        return _repository.UnblockTravelerAsync(
            actorId,
            travelerId,
            cancellationToken);
    }
}
