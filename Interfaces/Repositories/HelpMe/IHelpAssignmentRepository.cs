using Solo_Mate_backend.Services.HelpMe.Contracts;
using Solo_Mate_backend.Services.HelpMe.Lifecycle;

namespace Solo_Mate_backend.Interfaces.Repositories.HelpMe;

public interface IHelpAssignmentRepository
{
    Task<HelpAssignmentSnapshot?> GetByIdAsync(
        Guid assignmentId,
        CancellationToken cancellationToken);

    Task<HelpAssignmentSnapshot?> GetByRequestIdAsync(
        Guid requestId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<Guid>> ListActiveIdsByHelperAsync(
        Guid helperUserId,
        CancellationToken cancellationToken);

    Task<int> CountActiveByHelperAsync(
        Guid helperUserId,
        CancellationToken cancellationToken);

    Task<bool> TryTransitionAsync(
        Guid assignmentId,
        AssignmentStatus expectedStatus,
        AssignmentStatus nextStatus,
        string expectedVersion,
        DateTimeOffset occurredAt,
        CancellationToken cancellationToken);
}
