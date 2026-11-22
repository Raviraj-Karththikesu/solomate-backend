using System;
using System.Threading;
using System.Threading.Tasks;
using Solo_Mate_backend.DTOs.ConnectMe;

namespace Solo_Mate_backend.Interfaces.Repositories.ConnectMe;

/// <summary>
/// Atomic persistence operations for the approved
/// Connect Me core lifecycle.
///
/// Actor identity must originate from authenticated
/// server context. Implementations must recheck
/// current authorization within transaction boundaries.
/// </summary>
public interface IConnectionLifecycleRepository
{
    /// <summary>
    /// Creates a pending request atomically.
    /// Enforces active traveler eligibility, canonical
    /// pair rules, effective blocks and uniqueness.
    /// Reconnection of disconnected pairs is deferred.
    /// </summary>
    Task<ConnectionRequestResponseDto>
        CreateConnectionRequestAsync(
            Guid actorId,
            Guid recipientId,
            CancellationToken cancellationToken = default);

    /// <summary>
    /// Performs an authorized disconnection without
    /// deleting historical connections or chat records.
    /// Repeated calls must not duplicate lifecycle changes.
    /// </summary>
    Task DisconnectAsync(
        Guid actorId,
        Guid connectionId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Persists a directional block atomically.
    /// Applies only approved relationship restrictions.
    /// Must not automatically delete message history.
    /// </summary>
    Task BlockTravelerAsync(
        Guid actorId,
        Guid travelerId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes only the actor-owned directional block.
    /// Preserves an independent reverse-direction block.
    /// Must not automatically restore disconnected
    /// relationships or previously hidden messages.
    /// </summary>
    Task UnblockTravelerAsync(
        Guid actorId,
        Guid travelerId,
        CancellationToken cancellationToken = default);
}
