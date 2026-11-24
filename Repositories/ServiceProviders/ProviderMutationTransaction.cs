using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.Services.ServiceProviders;
namespace Solo_Mate_backend.Repositories.ServiceProviders;
/// <summary>
/// Executes standalone service-provider mutations within
/// a short Serializable SQL Server transaction.
///
/// Callers must perform ownership, authorization,
/// eligibility, lifecycle and rowversion checks inside
/// the supplied operation.
///
/// This helper does not retry uncertain writes or perform
/// external side effects.
/// </summary>
internal static class ProviderMutationTransaction
{
    public static async Task<TResult> ExecuteAsync<TResult>(
        AppDbContext context,
        Func<AppDbContext, CancellationToken, Task<TResult>> operation,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(operation);
        cancellationToken.ThrowIfCancellationRequested();
        if (!context.Database.IsSqlServer())
        {
            throw new InvalidOperationException(
                "Provider mutations require SQL Server.");
        }
        if (context.Database.CurrentTransaction is not null ||
            System.Transactions.Transaction.Current is not null ||
            global::System.Transactions.TransactionsDatabaseFacadeExtensions.GetEnlistedTransaction(context.Database) is not null)
        {
            throw new InvalidOperationException(
                "Provider mutations require a standalone transaction.");
        }
        if (context.ChangeTracker.Entries().Any())
        {
            throw new InvalidOperationException(
                "Provider mutations require a clean change tracker.");
        }
        var executionStrategy =
            context.Database.CreateExecutionStrategy();
        // Do not automatically replay mutations following
        // a transient failure or uncertain commit outcome.
        // A retry-enabled configuration requires an
        // explicitly approved safe mutation retry policy.
        if (executionStrategy.RetriesOnFailure)
        {
            throw new InvalidOperationException(
                "Automatic provider mutation retries are not authorized.");
        }
        try
        {
            await using var transaction =
                await context.Database.BeginTransactionAsync(
                    IsolationLevel.Serializable,
                    cancellationToken);
            TResult result;
            try
            {
                // The operation must perform all authorization,
                // effective record and concurrency checks here.
                // It must save only approved changes and return
                // a response projected from persisted values.
                result = await operation(
                    context,
                    cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                throw new ProviderOperationException(
                    ProviderOperationError.Conflict,
                    "The record has changed. Reload the latest version and retry.");
            }
            // Prevent an operation from accidentally returning
            // success with unsaved entity modifications.
            if (context.ChangeTracker.HasChanges())
            {
                throw new InvalidOperationException(
                    "Provider mutation contains unsaved changes.");
            }
            cancellationToken.ThrowIfCancellationRequested();
            await transaction.CommitAsync(
                cancellationToken);
            // Never return success before commit completes.
            return result;
        }
        catch (Microsoft.Data.SqlClient.SqlException error)
            when (error.Number == 1205)
        {
            // SQL Server rolled back the deadlock victim.
            // Never automatically replay the mutation.
            throw new ProviderOperationException(
                ProviderOperationError.Conflict,
                "Concurrent operation conflict. Reload and retry.");
        }
        catch (DbUpdateException error)
            when (error.InnerException is
                Microsoft.Data.SqlClient.SqlException sql &&
                sql.Number == 1205)
        {
            throw new ProviderOperationException(
                ProviderOperationError.Conflict,
                "Concurrent operation conflict. Reload and retry.");
        }
        catch (InvalidOperationException error)
            when (
                error.InnerException is
                    Microsoft.Data.SqlClient.SqlException
                    { Number: 1205 } ||
                error.InnerException is
                    DbUpdateException
                    {
                        InnerException:
                            Microsoft.Data.SqlClient.SqlException
                            { Number: 1205 }
                    })
        {
            // EF Core may wrap a confirmed SQL deadlock victim.
            // SQL Server has rolled back the victim.
            // Report a controlled conflict without automatic replay.
            throw new ProviderOperationException(
                ProviderOperationError.Conflict,
                "Concurrent operation conflict. Reload and retry.");
        }
        finally
        {
            // The context was verified to contain no tracked
            // entities before the transaction started.
            // Remove operation-owned tracked entities after
            // commit or failure.
            context.ChangeTracker.Clear();
        }
    }
}
