using Solo_Mate_backend.Services.HelpMe.Transactions;

namespace Solo_Mate_backend.Interfaces.Repositories.HelpMe;

/// <summary>
/// Proposed centralized transaction adapter.
/// No database implementation is authorized at this stage.
/// </summary>
public interface IHelpMeUnitOfWork
{
    /// <summary>
    /// Execute one business operation within one transaction.
    ///
    /// Commit only when ShouldCommit is true.
    ///
    /// Roll back when ShouldCommit is false.
    ///
    /// Roll back on exceptions or cancellation before commit.
    ///
    /// Return a successful result only after commit succeeds.
    ///
    /// State changes, history, idempotency records and outbox
    /// events must share the same transaction.
    ///
    /// Do not perform external delivery inside the transaction.
    ///
    /// An uncertain commit outcome must be reconciled through
    /// durable operation records before retrying mutations.
    /// </summary>
    Task<HelpTransactionResult<TResult>>
        ExecuteInTransactionAsync<TResult>(
            Func<
                CancellationToken,
                Task<HelpTransactionResult<TResult>>> operation,
            CancellationToken cancellationToken);
}
