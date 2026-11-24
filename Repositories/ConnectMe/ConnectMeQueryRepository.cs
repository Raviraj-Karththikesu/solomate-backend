using Solo_Mate_backend.Services.ConnectMe.Security;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.DTOs.ConnectMe;
using Solo_Mate_backend.Interfaces.Repositories.ConnectMe;

namespace Solo_Mate_backend.Repositories.ConnectMe;

/// <summary>
/// Composition of concrete actor-scoped query repositories.
/// No dependency injection registration or endpoint activation.
/// </summary>
public sealed class ConnectMeQueryRepository :
    IConnectMeQueryRepository
{
    private readonly ConnectMeRelationshipQueryRepository
        _relationships;

    private readonly ConnectMeMessageHistoryRepository
        _history;

    private readonly ConnectMeInboxRepository
        _inbox;

    public ConnectMeQueryRepository(
        AppDbContext db,
        ConnectMeCursorProtector cursorProtector)
    {
        ArgumentNullException.ThrowIfNull(db);

        _relationships =
            new ConnectMeRelationshipQueryRepository(db);

        _history =
            new ConnectMeMessageHistoryRepository(db, cursorProtector);

        _inbox = new ConnectMeInboxRepository(db, cursorProtector);
    }

    public Task<IReadOnlyList<ConnectionRequestResponseDto>>
        GetConnectionRequestsAsync(
            Guid actorId,
            CancellationToken cancellationToken = default)
    {
        return _relationships.GetConnectionRequestsAsync(
            actorId, cancellationToken);
    }

    public Task<IReadOnlyList<ConnectionResponseDto>>
        GetConnectionsAsync(
            Guid actorId,
            CancellationToken cancellationToken = default)
    {
        return _relationships.GetConnectionsAsync(
            actorId, cancellationToken);
    }

    public Task<MessageHistoryPageDto>
        GetMessageHistoryAsync(
            Guid actorId,
            Guid connectionId,
            MessageHistoryRequestDto request,
            CancellationToken cancellationToken = default)
    {
        return _history.GetMessageHistoryAsync(
            actorId, connectionId,
            request, cancellationToken);
    }

    public Task<ChatInboxPageDto> GetChatInboxAsync(
        Guid actorId,
        ChatInboxRequestDto request,
        CancellationToken cancellationToken = default)
    {
        return _inbox.GetChatInboxAsync(
            actorId, request, cancellationToken);
    }

    public Task<IReadOnlyList<BlockedTravelerDto>>
        GetBlockedTravelersAsync(
            Guid actorId,
            CancellationToken cancellationToken = default)
    {
        return _relationships.GetBlockedTravelersAsync(
            actorId, cancellationToken);
    }
}
