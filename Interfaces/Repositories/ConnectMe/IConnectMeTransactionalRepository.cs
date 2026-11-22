using System;
using System.Threading;
using System.Threading.Tasks;
using Solo_Mate_backend.DTOs.ConnectMe;

namespace Solo_Mate_backend.Interfaces.Repositories.ConnectMe;

/// <summary>
/// Proposed atomic persistence contracts.
/// Implementation requires centralized schema approval.
/// Actor identity must originate from authenticated server context.
/// </summary>
public interface IConnectMeTransactionalRepository
{
    Task<AcceptConnectionRequestResponseDto> AcceptRequestAsync(
        Guid actorId,
        Guid requestId,
        byte[] expectedVersion,
        CancellationToken cancellationToken = default);

    Task<ConnectionRequestResponseDto> DeclineRequestAsync(
        Guid actorId,
        Guid requestId,
        byte[] expectedVersion,
        CancellationToken cancellationToken = default);

    Task<ConnectionRequestResponseDto> CancelRequestAsync(
        Guid actorId,
        Guid requestId,
        byte[] expectedVersion,
        CancellationToken cancellationToken = default);

    Task<MessageResponseDto> SendMessageAsync(
        Guid actorId,
        SendMessageRequestDto request,
        string requestHash,
        CancellationToken cancellationToken = default);

    Task<MessageResponseDto> ForwardMessageAsync(
        Guid actorId,
        Guid sourceMessageId,
        ForwardMessageRequestDto request,
        string requestHash,
        CancellationToken cancellationToken = default);

    Task<MessageResponseDto> EditMessageAsync(
        Guid actorId,
        Guid messageId,
        EditMessageRequestDto request,
        CancellationToken cancellationToken = default);

    Task<MutationResultDto> DeleteForMeAsync(
        Guid actorId,
        Guid messageId,
        Guid operationId,
        string requestHash,
        CancellationToken cancellationToken = default);

    Task<MutationResultDto> DeleteForEveryoneAsync(
        Guid actorId,
        Guid messageId,
        Guid operationId,
        byte[] expectedVersion,
        string requestHash,
        CancellationToken cancellationToken = default);

    Task<MutationResultDto> ClearChatAsync(
        Guid actorId,
        Guid connectionId,
        Guid operationId,
        string requestHash,
        CancellationToken cancellationToken = default);

    Task<MutationResultDto> DeleteChatAsync(
        Guid actorId,
        Guid connectionId,
        Guid operationId,
        string requestHash,
        CancellationToken cancellationToken = default);

    Task<ChatPreferencesResponseDto> UpdatePreferencesAsync(
        Guid actorId,
        Guid connectionId,
        UpdateChatPreferencesDto request,
        CancellationToken cancellationToken = default);

    Task<MessageResponseDto?> GetCommittedMessageAsync(
        Guid actorId,
        Guid clientMessageId,
        string requestHash,
        CancellationToken cancellationToken = default);

    Task<MutationResultDto?> GetCommittedMutationAsync(
        Guid actorId,
        Guid operationId,
        string requestHash,
        CancellationToken cancellationToken = default);

    Task MarkDeliveredAsync(
        Guid actorId,
        Guid messageId,
        CancellationToken cancellationToken = default);

    Task MarkReadAsync(
        Guid actorId,
        Guid connectionId,
        long throughSequence,
        CancellationToken cancellationToken = default);

    Task<ReportTravelerResponseDto> CreateReportAsync(
        Guid actorId,
        ReportTravelerRequestDto request,
        CancellationToken cancellationToken = default);
}
