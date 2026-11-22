using System;
using System.Threading;
using System.Threading.Tasks;
using Solo_Mate_backend.DTOs.ConnectMe;

namespace Solo_Mate_backend.Interfaces.Repositories.ConnectMe;

public interface IChangeFeedRepository
{
    Task<bool> IsConnectionParticipantAsync(
        Guid connectionId,
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<ChangeFeedPageDto> GetChangesAsync(
        Guid connectionId,
        Guid userId,
        ChangeFeedRequestDto request,
        CancellationToken cancellationToken = default);
}