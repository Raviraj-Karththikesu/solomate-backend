using System;
using System.Threading;
using System.Threading.Tasks;
using Solo_Mate_backend.DTOs.ConnectMe;

namespace Solo_Mate_backend.Interfaces.Services.ConnectMe;

public interface IMessageService
{
    Task<MessageResponseDto> SendMessageAsync(
        Guid currentUserId,
        SendMessageRequestDto request,
        CancellationToken cancellationToken = default);

    Task<MessageHistoryPageDto> GetMessagesAsync(
        Guid currentUserId,
        Guid connectionId,
        MessageHistoryRequestDto request,
        CancellationToken cancellationToken = default);

    Task<ChatInboxPageDto> GetInboxAsync(
        Guid currentUserId,
        ChatInboxRequestDto request,
        CancellationToken cancellationToken = default);

    Task<MessageResponseDto> EditMessageAsync(
        Guid currentUserId,
        Guid messageId,
        EditMessageRequestDto request,
        CancellationToken cancellationToken = default);

    Task<MutationResultDto> DeleteForMeAsync(
        Guid currentUserId,
        Guid messageId,
        MutationOperationRequestDto request,
        CancellationToken cancellationToken = default);

    Task<MutationResultDto> DeleteForEveryoneAsync(
        Guid currentUserId,
        Guid messageId,
        DeleteForEveryoneRequestDto request,
        CancellationToken cancellationToken = default);

    Task MarkDeliveredAsync(
        Guid currentUserId,
        MessageReceiptRequestDto request,
        CancellationToken cancellationToken = default);

    Task MarkReadAsync(
        Guid currentUserId,
        MarkMessagesReadRequestDto request,
        CancellationToken cancellationToken = default);

    Task<ChatPreferencesResponseDto> UpdateChatPreferencesAsync(
        Guid currentUserId,
        Guid connectionId,
        UpdateChatPreferencesDto request,
        CancellationToken cancellationToken = default);

    Task<MutationResultDto> ClearChatAsync(
        Guid currentUserId,
        Guid connectionId,
        MutationOperationRequestDto request,
        CancellationToken cancellationToken = default);

    Task<MutationResultDto> DeleteChatAsync(
        Guid currentUserId,
        Guid connectionId,
        MutationOperationRequestDto request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Uses SenderId and ClientMessageId as the idempotency key.
    /// An equivalent retry returns the authorized committed result.
    /// Reusing the key for a different request is a conflict.
    /// </summary>
    Task<MessageResponseDto> ForwardMessageAsync(
    Guid currentUserId,
    Guid sourceMessageId,
    ForwardMessageRequestDto request,
    CancellationToken cancellationToken = default);
    Task<ChangeFeedPageDto> GetChangesAsync(
        Guid currentUserId,
        Guid connectionId,
        ChangeFeedRequestDto request,
        CancellationToken cancellationToken = default);

}
