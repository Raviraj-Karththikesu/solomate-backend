using Solo_Mate_backend.Services.HelpMe.Idempotency;

namespace Solo_Mate_backend.Interfaces.Repositories.HelpMe;

/// <summary>
/// Durable HelpMe operation records (IdempotencyOperations table).
/// Records are written in the same transaction as the business mutation, so
/// a stored record is always committed.
/// </summary>
public interface IHelpIdempotencyRepository
{
    Task<HelpIdempotencyRecord?> FindAsync(
        Guid actorUserId, string operationName, string idempotencyKey,
        CancellationToken cancellationToken);

    void Add(HelpIdempotencyRecord record);
}
