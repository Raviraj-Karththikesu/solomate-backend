using System;
using System.Threading;
using System.Threading.Tasks;

namespace Solo_Mate_backend.Interfaces.Repositories.ConnectMe;

public interface IMessageRepository
{
    Task<bool> IsConnectionParticipantAsync(
        Guid connectionId,
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<bool> IsConnectionActiveAsync(
        Guid connectionId,
        CancellationToken cancellationToken = default);

    Task<bool> MessageExistsAsync(
        Guid messageId,
        CancellationToken cancellationToken = default);

    Task<bool> IsMessageOwnerAsync(
        Guid messageId,
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<bool> IsMessageVisibleToUserAsync(
        Guid messageId,
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<bool> IsMessageInConnectionAsync(
        Guid messageId,
        Guid connectionId,
        CancellationToken cancellationToken = default);

    Task<bool> ClientMessageExistsAsync(
        Guid senderId,
        Guid clientMessageId,
        CancellationToken cancellationToken = default);

    Task<bool> HasBlockInConnectionAsync(
        Guid connectionId,
        CancellationToken cancellationToken = default);
}