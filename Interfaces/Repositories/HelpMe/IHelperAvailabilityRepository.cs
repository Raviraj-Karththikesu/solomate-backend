using Solo_Mate_backend.Services.HelpMe.Contracts;

namespace Solo_Mate_backend.Interfaces.Repositories.HelpMe;

public interface IHelperAvailabilityRepository
{
    Task<HelperAvailabilitySnapshot?> GetByUserIdAsync(
        Guid userId,
        CancellationToken cancellationToken);

    Task<bool> TrySetAvailabilityAsync(
        Guid userId,
        bool isAvailable,
        string expectedVersion,
        DateTimeOffset occurredAt,
        CancellationToken cancellationToken);
}
