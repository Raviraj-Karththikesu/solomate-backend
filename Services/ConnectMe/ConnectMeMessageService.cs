using System;
using System.ComponentModel.DataAnnotations;
using System.Threading;
using System.Threading.Tasks;
using Solo_Mate_backend.DTOs.ConnectMe;
using Solo_Mate_backend.Interfaces.Repositories.ConnectMe;
using Solo_Mate_backend.Interfaces.Services.ConnectMe;
using Solo_Mate_backend.Repositories.ConnectMe.Transactions;
using Solo_Mate_backend.Services.ConnectMe.Security;
using Solo_Mate_backend.Services.ConnectMe.Validation;

namespace Solo_Mate_backend.Services.ConnectMe;

/// <summary>
/// Connect Me message application service.
///
/// Authentication supplies the trusted actor identity.
/// Existing repositories retain ownership of authorization,
/// concurrency, persistence and transaction boundaries.
///
/// No external delivery or independent database commits
/// are performed by this service.
/// </summary>
public sealed class ConnectMeMessageService : IMessageService
{
    private readonly ConnectMeMessagePersistenceRepository _messages;

    private readonly ConnectMeMessageReceiptRepository _receipts;

    private readonly IConnectMePersonalMutationRepository _personal;

    private readonly IConnectMeQueryRepository _queries;

    private readonly IChangeFeedRepository _changes;

    public ConnectMeMessageService(
        ConnectMeMessagePersistenceRepository messages,
        ConnectMeMessageReceiptRepository receipts,
        IConnectMePersonalMutationRepository personal,
        IConnectMeQueryRepository queries,
        IChangeFeedRepository changes)
    {
        _messages = messages ??
            throw new ArgumentNullException(nameof(messages));

        _receipts = receipts ??
            throw new ArgumentNullException(nameof(receipts));

        _personal = personal ??
            throw new ArgumentNullException(nameof(personal));

        _queries = queries ??
            throw new ArgumentNullException(nameof(queries));

        _changes = changes ??
            throw new ArgumentNullException(nameof(changes));
    }

    public Task<MessageResponseDto> SendMessageAsync(
        Guid currentUserId,
        SendMessageRequestDto request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        MessagePayloadValidator.ValidateSendMessage(
            currentUserId,
            request);

        string fingerprint =
            ConnectMeFingerprint.ForSendMessage(
                currentUserId,
                request);

        return _messages.SendMessageAsync(
            currentUserId,
            request,
            fingerprint,
            cancellationToken);
    }

    public Task<MessageResponseDto> ForwardMessageAsync(
        Guid currentUserId,
        Guid sourceMessageId,
        ForwardMessageRequestDto request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        ConnectMeValidator.ValidateId(
            currentUserId,
            nameof(currentUserId));

        ConnectMeValidator.ValidateId(
            sourceMessageId,
            nameof(sourceMessageId));

        ConnectMeValidator.ValidateId(
            request.TargetConnectionId,
            nameof(request.TargetConnectionId));

        ConnectMeValidator.ValidateId(
            request.ClientMessageId,
            nameof(request.ClientMessageId));

        string fingerprint =
            ConnectMeFingerprint.ForForwardMessage(
                currentUserId,
                sourceMessageId,
                request);

        return _messages.ForwardMessageAsync(
            currentUserId,
            sourceMessageId,
            request,
            fingerprint,
            cancellationToken);
    }

    public Task<MessageResponseDto> EditMessageAsync(
        Guid currentUserId,
        Guid messageId,
        EditMessageRequestDto request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        ConnectMeValidator.ValidateId(
            currentUserId,
            nameof(currentUserId));

        ConnectMeValidator.ValidateId(
            messageId,
            nameof(messageId));

        ConnectMeValidator.ValidateVersion(
            request.ExpectedVersion);

        ConnectMeValidator.ValidateMessageText(
            request.Content);

        return _messages.EditMessageAsync(
            currentUserId,
            messageId,
            request,
            cancellationToken);
    }

    public Task<MessageHistoryPageDto> GetMessagesAsync(
        Guid currentUserId,
        Guid connectionId,
        MessageHistoryRequestDto request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        ConnectMeValidator.ValidateId(
            currentUserId,
            nameof(currentUserId));

        ConnectMeValidator.ValidateId(
            connectionId,
            nameof(connectionId));

        ConnectMeValidator.ValidatePagination(
            request.Limit);

        return _queries.GetMessageHistoryAsync(
            currentUserId,
            connectionId,
            request,
            cancellationToken);
    }

    public Task<ChatInboxPageDto> GetInboxAsync(
        Guid currentUserId,
        ChatInboxRequestDto request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        ConnectMeValidator.ValidateId(
            currentUserId,
            nameof(currentUserId));

        ConnectMeValidator.ValidatePagination(
            request.Limit);

        return _queries.GetChatInboxAsync(
            currentUserId,
            request,
            cancellationToken);
    }

    public Task<MutationResultDto> DeleteForMeAsync(
        Guid currentUserId,
        Guid messageId,
        MutationOperationRequestDto request,
        CancellationToken cancellationToken = default)
    {
        MessageMutationValidator.ValidateDeleteForMe(
            currentUserId,
            messageId,
            request);

        Guid operationId = request.OperationId!.Value;

        string fingerprint =
            ConnectMeFingerprint.ForDeleteForMe(
                currentUserId,
                messageId,
                operationId);

        return _personal.DeleteForMeAsync(
            currentUserId,
            messageId,
            operationId,
            fingerprint,
            cancellationToken);
    }

    public Task<MutationResultDto> DeleteForEveryoneAsync(
        Guid currentUserId,
        Guid messageId,
        DeleteForEveryoneRequestDto request,
        CancellationToken cancellationToken = default)
    {
        // Existing interface retained.
        // Runtime operation remains deliberately disabled.
        // No route or persistence activation is authorized
        // until the outstanding business policy is resolved.

        throw new NotSupportedException(
            "Delete for everyone is not enabled.");
    }

    public Task<MutationResultDto> ClearChatAsync(
        Guid currentUserId,
        Guid connectionId,
        ChatMutationRequestDto request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        ConnectMeValidator.ValidateId(
            currentUserId,
            nameof(currentUserId));

        ConnectMeValidator.ValidateId(
            connectionId,
            nameof(connectionId));

        ConnectMeValidator.ValidateOperationId(
            request.OperationId);

        return _personal.ClearChatAsync(
            currentUserId,
            connectionId,
            request,
            cancellationToken);
    }

    public Task<MutationResultDto> DeleteChatAsync(
        Guid currentUserId,
        Guid connectionId,
        ChatMutationRequestDto request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        ConnectMeValidator.ValidateId(
            currentUserId,
            nameof(currentUserId));

        ConnectMeValidator.ValidateId(
            connectionId,
            nameof(connectionId));

        ConnectMeValidator.ValidateOperationId(
            request.OperationId);

        return _personal.DeleteChatAsync(
            currentUserId,
            connectionId,
            request,
            cancellationToken);
    }

    public Task<ChatPreferencesResponseDto>
        UpdateChatPreferencesAsync(
            Guid currentUserId,
            Guid connectionId,
            VersionedChatPreferencesRequestDto request,
            CancellationToken cancellationToken = default)
    {
        VersionedChatPreferencesValidator.ValidateUpdate(
            currentUserId,
            connectionId,
            request);

        return _personal.UpdatePreferencesAsync(
            currentUserId,
            connectionId,
            request,
            cancellationToken);
    }

    public Task MarkDeliveredAsync(
        Guid currentUserId,
        MessageReceiptRequestDto request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        ConnectMeValidator.ValidateId(
            currentUserId,
            nameof(currentUserId));

        ConnectMeValidator.ValidateId(
            request.MessageId,
            nameof(request.MessageId));

        return _receipts.MarkDeliveredAsync(
            currentUserId,
            request.MessageId!.Value,
            cancellationToken);
    }

    public Task MarkReadAsync(
        Guid currentUserId,
        MarkMessagesReadRequestDto request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        ConnectMeValidator.ValidateId(
            currentUserId,
            nameof(currentUserId));

        ConnectMeValidator.ValidateId(
            request.ConnectionId,
            nameof(request.ConnectionId));

        if (!request.ThroughSequence.HasValue ||
            request.ThroughSequence.Value <= 0)
        {
            throw new ValidationException(
                "A valid message sequence is required.");
        }

        return _receipts.MarkReadAsync(
            currentUserId,
            request.ConnectionId!.Value,
            request.ThroughSequence.Value,
            cancellationToken);
    }

    public Task<ChangeFeedPageDto> GetChangesAsync(
        Guid currentUserId,
        Guid connectionId,
        ChangeFeedRequestDto request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        ConnectMeValidator.ValidateId(
            currentUserId,
            nameof(currentUserId));

        ConnectMeValidator.ValidateId(
            connectionId,
            nameof(connectionId));

        ConnectMeValidator.ValidatePagination(
            request.Limit);

        return _changes.GetChangesAsync(
            connectionId,
            currentUserId,
            request,
            cancellationToken);
    }
}
