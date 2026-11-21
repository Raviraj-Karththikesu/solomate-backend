using System;
using System.Threading;
using System.Threading.Tasks;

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

    Task<long?> GetFixedCutoffSequenceAsync(
        Guid userId,
        Guid operationId,
        CancellationToken cancellationToken = default);
}