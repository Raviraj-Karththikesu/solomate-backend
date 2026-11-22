using Solo_Mate_backend.Services.HelpMe.Contracts;

namespace Solo_Mate_backend.Interfaces.Repositories.HelpMe;

public interface IHelpStatusHistoryRepository
{
    Task AppendAsync(
        HelpStatusTransition transition,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<HelpStatusTransition>> GetByRequestAsync(
        Guid requestId,
        CancellationToken cancellationToken);
}
