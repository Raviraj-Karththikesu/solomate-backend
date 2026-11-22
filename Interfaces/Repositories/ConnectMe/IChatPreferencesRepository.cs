using System;
using System.Threading;
using System.Threading.Tasks;

namespace Solo_Mate_backend.Interfaces.Repositories.ConnectMe;

public interface IChatPreferencesRepository
{
    Task<bool> IsConnectionParticipantAsync(
        Guid connectionId,
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<bool> PreferencesExistAsync(
        Guid connectionId,
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<byte[]?> GetPreferenceVersionAsync(
        Guid connectionId,
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<long> GetLastClearedSequenceAsync(
        Guid connectionId,
        Guid userId,
        CancellationToken cancellationToken = default);
}