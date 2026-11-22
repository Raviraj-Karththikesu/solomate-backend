using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Solo_Mate_backend.DTOs.ConnectMe;

namespace Solo_Mate_backend.Interfaces.Repositories.ConnectMe;

/// <summary>
/// Actor-scoped Connect Me read operations.
///
/// Implementations must enforce current account eligibility,
/// resource ownership, conversation membership and applicable
/// visibility restrictions before returning DTO projections.
///
/// Never return private persistence entities or raw media keys.
/// </summary>
public interface IConnectMeQueryRepository
{
    /// <summary>
    /// Returns only requests involving the authorized actor.
    /// </summary>
    Task<IReadOnlyList<ConnectionRequestResponseDto>>
        GetConnectionRequestsAsync(
            Guid actorId,
            CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns authorized connection projections
    /// involving the actor.
    /// </summary>
    Task<IReadOnlyList<ConnectionResponseDto>>
        GetConnectionsAsync(
            Guid actorId,
            CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns authorized paginated conversation history.
    /// Applies user-specific visibility, clear cutoffs,
    /// deletion redaction and approved access rules.
    /// </summary>
    Task<MessageHistoryPageDto> GetMessageHistoryAsync(
        Guid actorId,
        Guid connectionId,
        MessageHistoryRequestDto request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the actor's authorized paginated inbox.
    /// Applies actor-specific conversation preferences,
    /// visibility and unread-message calculations.
    /// </summary>
    Task<ChatInboxPageDto> GetChatInboxAsync(
        Guid actorId,
        ChatInboxRequestDto request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns only travelers blocked by the actor.
    /// Uses approved public profile information.
    /// </summary>
    Task<IReadOnlyList<BlockedTravelerDto>>
        GetBlockedTravelersAsync(
            Guid actorId,
            CancellationToken cancellationToken = default);
}
