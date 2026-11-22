using System.Data.Common;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Solo_Mate_backend.Models;

namespace SoloMate.Jwt.SqlServerTests;

internal sealed class TransactionProbe : DbTransactionInterceptor
{
    internal int Attempts { get; private set; }
    internal int Rollbacks { get; private set; }
    internal Guid? RejectCommitFor { get; set; }
    internal int RowsSeenBeforeRollback { get; private set; }

    public override ValueTask<DbTransaction> TransactionStartedAsync(DbConnection connection,
        TransactionEndEventData data, DbTransaction result, CancellationToken ct = default)
    {
        Attempts++;
        return ValueTask.FromResult(result);
    }

    public override async ValueTask<InterceptionResult> TransactionCommittingAsync(DbTransaction transaction,
        TransactionEventData data, InterceptionResult result, CancellationToken ct = default)
    {
        if (RejectCommitFor is Guid id)
        {
            using var command = transaction.Connection!.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = "SELECT COUNT(*) FROM dbo.RefreshSessions WHERE UserId=@id";
            command.Parameters.Add(new SqlParameter("@id", id));
            RowsSeenBeforeRollback = (int)(await command.ExecuteScalarAsync(ct))!;
            throw new InvalidOperationException("Pre-commit test fault.");
        }
        return result;
    }

    public override Task TransactionRolledBackAsync(DbTransaction transaction, TransactionEndEventData data,
        CancellationToken ct = default)
    {
        Rollbacks++;
        return Task.CompletedTask;
    }
}

internal sealed class SaveProbe : SaveChangesInterceptor
{
    internal bool RejectAudit { get; set; }
    internal int SqlError { get; private set; }
    internal int Conflicts { get; private set; }
    internal bool PauseOnce { get; set; }
    internal TaskCompletionSource Ready { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    internal TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData data,
        InterceptionResult<int> result, CancellationToken ct = default)
    {
        if (RejectAudit)
            data.Context!.ChangeTracker.Entries<AuthAuditEvent>().Single().Entity.UserId = Guid.NewGuid();
        if (PauseOnce)
        {
            PauseOnce = false;
            Ready.SetResult();
            await Release.Task.WaitAsync(TimeSpan.FromSeconds(45), ct);
        }
        return result;
    }

    public override ValueTask<InterceptionResult> ThrowingConcurrencyExceptionAsync(ConcurrencyExceptionEventData data,
        InterceptionResult result, CancellationToken ct = default)
    {
        Conflicts++;
        return ValueTask.FromResult(result);
    }

    public override Task SaveChangesFailedAsync(DbContextErrorEventData data, CancellationToken ct = default)
    {
        if (data.Exception.GetBaseException() is SqlException error) SqlError = error.Number;
        return Task.CompletedTask;
    }
}
