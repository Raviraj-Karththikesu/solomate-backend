using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Interfaces.Repositories;

public sealed class PackSchemaUnavailableException(Exception cause)
    : Exception("The Pack Checker schema is unavailable.", cause);

public interface IPackCheckerRepository
{
    Task<TravelerPackList?> ReadAsync(Guid travelerId, CancellationToken ct);
    Task<bool> TrySaveAsync(Guid travelerId, long expectedRevision, string tripJson, CancellationToken ct);
}
