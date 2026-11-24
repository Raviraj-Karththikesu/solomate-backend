using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Solo_Mate_backend.DTOs.ConnectMe;
using Solo_Mate_backend.Interfaces.Repositories.ConnectMe;
using Solo_Mate_backend.Repositories.ConnectMe.Transactions;
using Solo_Mate_backend.Services.ConnectMe.Validation;

namespace Solo_Mate_backend.Services.ConnectMe;

/// <summary>
/// Application service for approved Connect Me
/// connection lifecycle and relationship queries.
///
/// Reuses existing transactional persistence and
/// actor-scoped query implementations.
///
/// Full IConnectMeService composition remains separate.
/// No independent persistence, notification delivery,
/// automatic reconnection or external publication.
/// </summary>
public sealed class ConnectMeRelationshipService
{
    private readonly ConnectMeConnectionLifecycleRepository _lifecycle;

    private readonly IConnectMeQueryRepository _queries;

    public ConnectMeRelationshipService(
        ConnectMeConnectionLifecycleRepository lifecycle,
        IConnectMeQueryRepository queries)
    {
        _lifecycle = lifecycle ??
            throw new ArgumentNullException(nameof(lifecycle));

        _queries = queries ??
            throw new ArgumentNullException(nameof(queries));
    }

    public Task<ConnectionRequestResponseDto> SendRequestAsync(
        Guid currentUserId,
        CreateConnectionRequestDto request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        ConnectionRequestValidator.ValidateSendRequest(
            currentUserId,
            request.RecipientId);

        return _lifecycle.CreateConnectionRequestAsync(
            currentUserId,
            request.RecipientId!.Value,
            cancellationToken);
    }

    public Task<IReadOnlyList<ConnectionRequestResponseDto>>
        GetRequestsAsync(
            Guid currentUserId,
            CancellationToken cancellationToken = default)
    {
        ValidateActor(currentUserId);

        return _queries.GetConnectionRequestsAsync(
            currentUserId,
            cancellationToken);
    }

    public Task<AcceptConnectionRequestResponseDto>
        AcceptRequestAsync(
            Guid currentUserId,
            Guid requestId,
            RequestActionDto request,
            CancellationToken cancellationToken = default)
    {
        ValidateRequestAction(
            currentUserId,
            requestId,
            request);

        return _lifecycle.AcceptRequestAsync(
            currentUserId,
            requestId,
            request.ExpectedVersion,
            cancellationToken);
    }

    public Task<ConnectionRequestResponseDto>
        DeclineRequestAsync(
            Guid currentUserId,
            Guid requestId,
            RequestActionDto request,
            CancellationToken cancellationToken = default)
    {
        ValidateRequestAction(
            currentUserId,
            requestId,
            request);

        return _lifecycle.DeclineRequestAsync(
            currentUserId,
            requestId,
            request.ExpectedVersion,
            cancellationToken);
    }

    public Task<ConnectionRequestResponseDto>
        CancelRequestAsync(
            Guid currentUserId,
            Guid requestId,
            RequestActionDto request,
            CancellationToken cancellationToken = default)
    {
        ValidateRequestAction(
            currentUserId,
            requestId,
            request);

        return _lifecycle.CancelRequestAsync(
            currentUserId,
            requestId,
            request.ExpectedVersion,
            cancellationToken);
    }

    public Task<IReadOnlyList<ConnectionResponseDto>>
        GetConnectionsAsync(
            Guid currentUserId,
            CancellationToken cancellationToken = default)
    {
        ValidateActor(currentUserId);

        return _queries.GetConnectionsAsync(
            currentUserId,
            cancellationToken);
    }

    public Task DisconnectAsync(
        Guid currentUserId,
        Guid connectionId,
        CancellationToken cancellationToken = default)
    {
        ValidateActor(currentUserId);

        ConnectMeValidator.ValidateId(
            connectionId,
            nameof(connectionId));

        return _lifecycle.DisconnectAsync(
            currentUserId,
            connectionId,
            cancellationToken);
    }

    public Task<IReadOnlyList<BlockedTravelerDto>>
        GetBlockedTravelersAsync(
            Guid currentUserId,
            CancellationToken cancellationToken = default)
    {
        ValidateActor(currentUserId);

        return _queries.GetBlockedTravelersAsync(
            currentUserId,
            cancellationToken);
    }

    private static void ValidateActor(Guid currentUserId)
    {
        ConnectMeValidator.ValidateId(
            currentUserId,
            nameof(currentUserId));
    }

    private static void ValidateRequestAction(
        Guid currentUserId,
        Guid requestId,
        RequestActionDto request)
    {
        ArgumentNullException.ThrowIfNull(request);

        ValidateActor(currentUserId);

        ConnectMeValidator.ValidateId(
            requestId,
            nameof(requestId));

        ConnectMeValidator.ValidateVersion(
            request.ExpectedVersion);
    }
}
