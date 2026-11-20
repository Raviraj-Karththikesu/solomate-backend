using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Solo_Mate_backend.DTOs.ConnectMe;

namespace Solo_Mate_backend.Interfaces.Services.ConnectMe;

public interface IConnectMeService
{
    Task<IReadOnlyList<TravelerDiscoveryDto>> DiscoverTravelersAsync(
        Guid currentUserId,
        TravelerSearchRequestDto request,
        CancellationToken cancellationToken = default);

    Task<TravelerDiscoveryDto?> GetTravelerAsync(
        Guid currentUserId,
        Guid travelerId,
        CancellationToken cancellationToken = default);

    Task<ConnectionRequestResponseDto> SendRequestAsync(
        Guid currentUserId,
        CreateConnectionRequestDto request,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ConnectionRequestResponseDto>> GetRequestsAsync(
        Guid currentUserId,
        CancellationToken cancellationToken = default);

    Task<ConnectionRequestResponseDto> AcceptRequestAsync(
        Guid currentUserId,
        Guid requestId,
        RequestActionDto request,
        CancellationToken cancellationToken = default);

    Task<ConnectionRequestResponseDto> DeclineRequestAsync(
        Guid currentUserId,
        Guid requestId,
        RequestActionDto request,
        CancellationToken cancellationToken = default);

    Task<ConnectionRequestResponseDto> CancelRequestAsync(
        Guid currentUserId,
        Guid requestId,
        RequestActionDto request,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ConnectionResponseDto>> GetConnectionsAsync(
        Guid currentUserId,
        CancellationToken cancellationToken = default);

    Task DisconnectAsync(
        Guid currentUserId,
        Guid connectionId,
        CancellationToken cancellationToken = default);

    Task BlockTravelerAsync(
        Guid currentUserId,
        BlockTravelerRequestDto request,
        CancellationToken cancellationToken = default);

    Task UnblockTravelerAsync(
        Guid currentUserId,
        Guid travelerId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<BlockedTravelerDto>> GetBlockedTravelersAsync(
        Guid currentUserId,
        CancellationToken cancellationToken = default);

    Task<ReportTravelerResponseDto> ReportTravelerAsync(
        Guid currentUserId,
        ReportTravelerRequestDto request,
        CancellationToken cancellationToken = default);
}