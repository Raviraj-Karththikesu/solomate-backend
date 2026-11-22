using Solo_Mate_backend.Services.HelpMe.Contracts;
using Solo_Mate_backend.Services.HelpMe.Lifecycle;

namespace Solo_Mate_backend.Interfaces.Repositories.HelpMe;

public interface IHelpRequestRepository
{
    Task<HelpRequestSnapshot?> GetByIdAsync(
        Guid requestId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<HelpRequestSnapshot>> GetByRequesterAsync(
        Guid requesterUserId,
        CancellationToken cancellationToken);

    Task<int> CountActiveRequestsAsync(
        Guid requesterUserId,
        CancellationToken cancellationToken);

    Task<bool> TryTransitionAsync(
        Guid requestId,
        HelpRequestStatus expectedStatus,
        HelpRequestStatus nextStatus,
        string expectedVersion,
        DateTimeOffset occurredAt,
        CancellationToken cancellationToken);
}
