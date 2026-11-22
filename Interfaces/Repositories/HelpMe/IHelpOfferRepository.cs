using Solo_Mate_backend.Services.HelpMe.Contracts;
using Solo_Mate_backend.Services.HelpMe.Lifecycle;

namespace Solo_Mate_backend.Interfaces.Repositories.HelpMe;

public interface IHelpOfferRepository
{
    Task<HelpOfferSnapshot?> GetByIdAsync(
        Guid offerId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<HelpOfferSnapshot>> GetPendingByHelperAsync(
        Guid helperUserId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<HelpOfferSnapshot>> GetByRequestAsync(
        Guid requestId,
        CancellationToken cancellationToken);

    Task<bool> TryTransitionAsync(
        Guid offerId,
        HelpOfferStatus expectedStatus,
        HelpOfferStatus nextStatus,
        string expectedVersion,
        DateTimeOffset occurredAt,
        CancellationToken cancellationToken);

    Task<int> WithdrawPendingByRequestAsync(
        Guid requestId,
        DateTimeOffset occurredAt,
        CancellationToken cancellationToken);

    Task<int> WithdrawPendingByHelperAsync(
        Guid helperUserId,
        DateTimeOffset occurredAt,
        CancellationToken cancellationToken);
}
