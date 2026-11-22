using Solo_Mate_backend.Services.HelpMe.Contracts;

namespace Solo_Mate_backend.Interfaces.Repositories.HelpMe;

public interface IHelpFeedbackRepository
{
    Task<HelpFeedbackSnapshot?> GetByRequestIdAsync(
        Guid requestId,
        CancellationToken cancellationToken);

    Task<bool> ExistsAsync(
        Guid requestId,
        CancellationToken cancellationToken);

    Task AddAsync(
        HelpFeedbackSnapshot feedback,
        CancellationToken cancellationToken);
}
