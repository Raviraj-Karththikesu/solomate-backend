using Solo_Mate_backend.Data;
using Solo_Mate_backend.DTOs.ConnectMe;
using Solo_Mate_backend.Services.ConnectMe.Security;
using Solo_Mate_backend.Services.ConnectMe.Validation;

namespace Solo_Mate_backend.Repositories.ConnectMe.Transactions;

/// <summary>
/// Retrieves an authorized committed mutation result
/// inside the caller-owned serializable transaction.
///
/// This guard does not execute mutations or independently
/// save, commit or publish events.
/// </summary>
public sealed class ConnectMeTransactionalReplayGuard
{
    private readonly ConnectMeTransactionExecutor _transaction;
    private readonly ConnectMeMutationOperationRepository _repository;

    public ConnectMeTransactionalReplayGuard(AppDbContext db)
    {
        ArgumentNullException.ThrowIfNull(db);

        _transaction = new ConnectMeTransactionExecutor(db);
        _repository = new ConnectMeMutationOperationRepository(db);
    }

    public async Task<MutationResultDto?> GetCommittedResultAsync(
        Guid actorId,
        Guid operationId,
        string serverGeneratedHash,
        CancellationToken cancellationToken = default)
    {
        _transaction.RequireActiveTransaction();

        ConnectMeValidator.ValidateId(
            actorId, nameof(actorId));

        ConnectMeValidator.ValidateOperationId(operationId);

        _ = ConnectMeFingerprint.ToDatabaseBytes(
            serverGeneratedHash);

        return await _repository
            .GetAuthorizedCommittedResultAsync(
                actorId,
                operationId,
                serverGeneratedHash,
                cancellationToken);
    }
}
