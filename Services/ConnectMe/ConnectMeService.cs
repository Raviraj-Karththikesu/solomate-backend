using Solo_Mate_backend.DTOs.ConnectMe;
using Solo_Mate_backend.Interfaces.Services.ConnectMe;

namespace Solo_Mate_backend.Services.ConnectMe;

/// <summary>
/// Unified application contract for Connect Me.
/// Delegates authorization, validation and persistence
/// to existing approved application services.
/// Does not own transactions or publish runtime events.
/// </summary>
public sealed class ConnectMeService : IConnectMeService
{
    private readonly ConnectMeDiscoveryResponseService _discovery;
    private readonly ConnectMeRelationshipService _relationships;
    private readonly ConnectMeBlockApplicationService _blocks;
    private readonly ConnectMeTravelerReportService _reports;

    public ConnectMeService(
        ConnectMeDiscoveryResponseService discovery,
        ConnectMeRelationshipService relationships,
        ConnectMeBlockApplicationService blocks,
        ConnectMeTravelerReportService reports)
    {
        _discovery = discovery ??
            throw new ArgumentNullException(nameof(discovery));

        _relationships = relationships ??
            throw new ArgumentNullException(nameof(relationships));

        _blocks = blocks ??
            throw new ArgumentNullException(nameof(blocks));

        _reports = reports ??
            throw new ArgumentNullException(nameof(reports));
    }

    public Task<TravelerDiscoveryPageDto> DiscoverTravelersAsync(
        Guid currentUserId,
        TravelerSearchRequestDto request,
        CancellationToken cancellationToken = default)
        => _discovery.DiscoverTravelersAsync(
            currentUserId, request, cancellationToken);

    public Task<TravelerProfileDto?> GetTravelerAsync(
        Guid currentUserId,
        Guid travelerId,
        CancellationToken cancellationToken = default)
        => _discovery.GetTravelerAsync(
            currentUserId, travelerId, cancellationToken);

    public Task<ConnectionRequestResponseDto> SendRequestAsync(
        Guid currentUserId,
        CreateConnectionRequestDto request,
        CancellationToken cancellationToken = default)
        => _relationships.SendRequestAsync(
            currentUserId, request, cancellationToken);

    public Task<IReadOnlyList<ConnectionRequestResponseDto>>
        GetRequestsAsync(
            Guid currentUserId,
            CancellationToken cancellationToken = default)
        => _relationships.GetRequestsAsync(
            currentUserId, cancellationToken);

    public Task<AcceptConnectionRequestResponseDto>
        AcceptRequestAsync(
            Guid currentUserId,
            Guid requestId,
            RequestActionDto request,
            CancellationToken cancellationToken = default)
        => _relationships.AcceptRequestAsync(
            currentUserId, requestId, request, cancellationToken);

    public Task<ConnectionRequestResponseDto>
        DeclineRequestAsync(
            Guid currentUserId,
            Guid requestId,
            RequestActionDto request,
            CancellationToken cancellationToken = default)
        => _relationships.DeclineRequestAsync(
            currentUserId, requestId, request, cancellationToken);

    public Task<ConnectionRequestResponseDto>
        CancelRequestAsync(
            Guid currentUserId,
            Guid requestId,
            RequestActionDto request,
            CancellationToken cancellationToken = default)
        => _relationships.CancelRequestAsync(
            currentUserId, requestId, request, cancellationToken);

    public Task<IReadOnlyList<ConnectionResponseDto>>
        GetConnectionsAsync(
            Guid currentUserId,
            CancellationToken cancellationToken = default)
        => _relationships.GetConnectionsAsync(
            currentUserId, cancellationToken);

    public Task DisconnectAsync(
        Guid currentUserId,
        Guid connectionId,
        CancellationToken cancellationToken = default)
        => _relationships.DisconnectAsync(
            currentUserId, connectionId, cancellationToken);

    public async Task BlockTravelerAsync(
        Guid currentUserId,
        BlockTravelerRequestDto request,
        CancellationToken cancellationToken = default)
    {
        await _blocks.BlockTravelerAsync(
            currentUserId, request, cancellationToken);
    }

    public async Task UnblockTravelerAsync(
        Guid currentUserId,
        Guid travelerId,
        CancellationToken cancellationToken = default)
    {
        await _blocks.UnblockTravelerAsync(
            currentUserId, travelerId, cancellationToken);
    }

    public Task<IReadOnlyList<BlockedTravelerDto>>
        GetBlockedTravelersAsync(
            Guid currentUserId,
            CancellationToken cancellationToken = default)
        => _relationships.GetBlockedTravelersAsync(
            currentUserId, cancellationToken);

    public Task<ReportTravelerResponseDto>
        ReportTravelerAsync(
            Guid currentUserId,
            ReportTravelerRequestDto request,
            CancellationToken cancellationToken = default)
        => _reports.ReportTravelerAsync(
            currentUserId, request, cancellationToken);
}