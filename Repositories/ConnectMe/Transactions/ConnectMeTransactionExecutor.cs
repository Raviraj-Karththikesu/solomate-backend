using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Solo_Mate_backend.Data;

namespace Solo_Mate_backend.Repositories.ConnectMe.Transactions;

/// <summary>
/// Owns the transaction boundary for Connect Me operations.
/// Participating repositories must use the same AppDbContext.
/// Independent commits and external event publication
/// inside the operation are prohibited.
/// </summary>
public sealed class ConnectMeTransactionExecutor
{
    private readonly AppDbContext _db;

    public ConnectMeTransactionExecutor(AppDbContext db)
    {
        _db = db ??
            throw new ArgumentNullException(nameof(db));
    }

    public async Task<TResult> ExecuteAsync<TResult>(
        Func<CancellationToken, Task<TResult>> operation,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(operation);

        cancellationToken.ThrowIfCancellationRequested();

        if (_db.Database.CurrentTransaction is not null ||
            System.Transactions.Transaction.Current is not null)
        {
            throw new InvalidOperationException(
                "Nested transaction ownership is not permitted.");
        }

        if (_db.ChangeTracker.HasChanges())
        {
            throw new InvalidOperationException(
                "Pending changes exist outside the operation.");
        }

        if (_db.Database.CreateExecutionStrategy()
            .RetriesOnFailure)
        {
            throw new InvalidOperationException(
                "Automatic transaction retries are not approved.");
        }

        // Avoid stale tracked entities from earlier operations.
        _db.ChangeTracker.Clear();

        await using var transaction =
            await _db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken);

        try
        {
            TResult result = await operation(
                cancellationToken);

            if (_db.Database.CurrentTransaction
                    ?.TransactionId !=
                transaction.TransactionId)
            {
                throw new InvalidOperationException(
                    "Transaction ownership was changed.");
            }

            await _db.SaveChangesAsync(
                cancellationToken);

            cancellationToken.ThrowIfCancellationRequested();

            await transaction.CommitAsync(
                cancellationToken);

            return result;
        }
        catch
        {
            try
            {
                await transaction.RollbackAsync(
                    CancellationToken.None);
            }
            finally
            {
                _db.ChangeTracker.Clear();
            }

            throw;
        }
    }

    public void RequireActiveTransaction()
    {
        var transaction =
            _db.Database.CurrentTransaction;

        if (transaction is null ||
            transaction.GetDbTransaction().IsolationLevel
                != IsolationLevel.Serializable)
        {
            throw new InvalidOperationException(
                "An active serializable transaction is required.");
        }
    }
}
