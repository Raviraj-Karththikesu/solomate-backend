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

    Task EditMessageAsync(
        Guid currentUserId,
        Guid messageId,
        EditMessageRequestDto request,
        CancellationToken cancellationToken = default);

    Task DeleteForMeAsync(
        Guid currentUserId,
        Guid messageId,
        MutationOperationRequestDto request,
        CancellationToken cancellationToken = default);

    Task DeleteForEveryoneAsync(
        Guid currentUserId,
        Guid messageId,
        MutationOperationRequestDto request,
        CancellationToken cancellationToken = default);

    Task MarkDeliveredAsync(
        Guid currentUserId,
        MessageReceiptRequestDto request,
        CancellationToken cancellationToken = default);

    Task MarkReadAsync(
        Guid currentUserId,
        MarkMessagesReadRequestDto request,
        CancellationToken cancellationToken = default);

    Task UpdateChatPreferencesAsync(
        Guid currentUserId,
        Guid connectionId,
        UpdateChatPreferencesDto request,
        CancellationToken cancellationToken = default);

    Task ClearChatAsync(
        Guid currentUserId,
        Guid connectionId,
        MutationOperationRequestDto request,
        CancellationToken cancellationToken = default);

    Task DeleteChatAsync(
        Guid currentUserId,
        Guid connectionId,
        MutationOperationRequestDto request,
        CancellationToken cancellationToken = default);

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