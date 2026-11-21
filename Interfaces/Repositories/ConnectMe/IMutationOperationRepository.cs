using System;
using System.Threading;
using System.Threading.Tasks;
using Solo_Mate_backend.DTOs.ConnectMe;

namespace Solo_Mate_backend.Interfaces.Repositories.ConnectMe;

public interface IMutationOperationRepository
{
    Task<bool> OperationExistsAsync(
        Guid userId,
        Guid operationId,
        CancellationToken cancellationToken = default);

    Task<string?> GetRequestHashAsync(
        Guid userId,
        Guid operationId,
        CancellationToken cancellationToken = default);

    Task<string?> GetOperationResultAsync(
        Guid userId,
        Guid operationId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns only a successfully committed result belonging
    /// to the actor and matching the canonical request hash.
    /// Rechecks authorization before returning any result.
    /// Throws UnauthorizedAccessException for denied access.
    /// Throws InvalidOperationException for conflicting metadata.
    /// Returns null when no committed result is available.
    /// Runtime implementation requires centralized schema approval.
    /// </summary>
    Task<MutationResultDto?> GetAuthorizedCommittedResultAsync(
        Guid userId,
        Guid operationId,
        string requestHash,
        CancellationToken cancellationToken = default);

    Task<long?> GetFixedCutoffSequenceAsync(
        Guid userId,
        Guid operationId,
        CancellationToken cancellationToken = default);
}