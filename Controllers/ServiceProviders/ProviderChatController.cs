using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Solo_Mate_backend.Controllers.ConnectMe;
using Solo_Mate_backend.DTOs.ConnectMe;
using Solo_Mate_backend.Interfaces.Services.ConnectMe;
using Solo_Mate_backend.Interfaces.Services.ServiceProviders;
using Solo_Mate_backend.Services.Authentication;
using Solo_Mate_backend.Services.ConnectMe;
using Solo_Mate_backend.Services.ServiceProviders;

namespace Solo_Mate_backend.Controllers.ServiceProviders;

/// <summary>
/// Traveler side: open a chat with the business behind a Local Lens service. Messages
/// then use the normal Connect Me chat endpoints with the returned connection id.
/// </summary>
[NonController]
[ApiController]
[ConnectMeApi]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Authorize(Roles = AuthConstants.Roles.Traveler)]
[Route("api/v1/local-lens")]
public sealed class LocalLensChatController(ProviderChatService chat) : ControllerBase
{
    [HttpPost("listings/{listingId:guid}/chat")]
    public async Task<IActionResult> Start(Guid listingId, CancellationToken ct)
    {
        var started = await chat.StartFromListingAsync(ConnectMeApiAttribute.GetActor(User), listingId, ct);
        return started is null ? NotFound() : Ok(started);
    }
}

/// <summary>
/// Provider side: the business inbox. The provider reads and replies as the business
/// chat account, only in conversations that belong to it.
/// </summary>
[NonController]
[ApiController]
[ConnectMeApi]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Authorize(Roles = AuthConstants.Roles.ServiceProvider)]
[Route("api/v1/provider/chat")]
public sealed class ProviderChatController(
    ProviderChatService chat,
    IMessageService messages,
    ConnectMeSignalRPublisher publisher) : ControllerBase
{
    private const int MaxInboxPages = 10;

    private static readonly HashSet<string> SendableKinds =
        new(["Text", "Image", "Pdf", "Location"], StringComparer.Ordinal);

    [HttpGet("conversations")]
    public async Task<ActionResult<ProviderChatInboxDto>> Conversations(
        [FromQuery] string? cursor, [FromQuery] int limit = 30, CancellationToken ct = default)
    {
        var owner = await OwnerAsync(ct);
        if (owner is null) return Forbid();

        var chatId = await chat.FindChatAccountAsync(owner.ProviderId, ct);
        if (chatId is null)
        {
            return new ProviderChatInboxDto([], null, false);
        }

        var page = await messages.GetInboxAsync(chatId.Value, new ChatInboxRequestDto
        {
            Cursor = cursor,
            Limit = Math.Clamp(limit, 1, 50),
        }, ct);
        var titles = await chat.EnquiryTitlesAsync(
            owner.ProviderId, chatId.Value, page.Conversations.Select(c => c.ConnectionId).ToArray(), ct);

        return new ProviderChatInboxDto(
            page.Conversations.Select(c => new ProviderChatConversationDto(
                c.ConnectionId,
                c.TravelerId,
                c.FullName,
                c.ProfileImageUrl,
                c.LastMessage,
                c.LastMessageAt,
                c.UnreadCount,
                c.IsBlocked,
                titles.TryGetValue(c.ConnectionId, out var title) ? title : null)).ToArray(),
            page.NextCursor,
            page.HasMore);
    }

    [HttpGet("unread-count")]
    public async Task<ActionResult<ProviderChatUnreadDto>> UnreadCount(CancellationToken ct)
    {
        var owner = await OwnerAsync(ct);
        if (owner is null) return Forbid();

        var chatId = await chat.FindChatAccountAsync(owner.ProviderId, ct);
        if (chatId is null)
        {
            return new ProviderChatUnreadDto(0, 0);
        }

        int messagesUnread = 0, conversationsUnread = 0;
        string? cursor = null;
        for (var i = 0; i < MaxInboxPages; i++)
        {
            var page = await messages.GetInboxAsync(chatId.Value, new ChatInboxRequestDto { Cursor = cursor, Limit = 50 }, ct);
            foreach (var c in page.Conversations.Where(c => c.UnreadCount > 0))
            {
                messagesUnread += c.UnreadCount;
                conversationsUnread++;
            }

            if (!page.HasMore || page.NextCursor is null) break;
            cursor = page.NextCursor;
        }

        return new ProviderChatUnreadDto(messagesUnread, conversationsUnread);
    }

    [HttpGet("conversations/{connectionId:guid}/messages")]
    public async Task<ActionResult<MessageHistoryPageDto>> Messages(
        Guid connectionId, [FromQuery] MessageHistoryRequestDto request, CancellationToken ct)
    {
        var chatId = await ConversationChatIdAsync(connectionId, ct);
        if (chatId is null) return NotFound();

        return await messages.GetMessagesAsync(chatId.Value, connectionId, request, ct);
    }

    [HttpPost("conversations/{connectionId:guid}/messages")]
    public async Task<ActionResult<MessageResponseDto>> Send(
        Guid connectionId, [FromBody] ProviderChatSendDto send, CancellationToken ct)
    {
        if (!SendableKinds.Contains(send.Kind))
        {
            return Problem(statusCode: 400, title: "Unsupported message kind.");
        }

        var chatId = await ConversationChatIdAsync(connectionId, ct);
        if (chatId is null) return NotFound();

        var result = await messages.SendMessageAsync(chatId.Value, new SendMessageRequestDto
        {
            ConnectionId = connectionId,
            ClientMessageId = send.ClientMessageId,
            Kind = send.Kind,
            Text = string.IsNullOrWhiteSpace(send.Text) ? null : send.Text,
            AttachmentIds = send.AttachmentIds ?? [],
            Location = send.Location,
        }, ct);
        await publisher.RefreshConversationAsync(chatId.Value, connectionId);
        return result;
    }

    [HttpPost("conversations/{connectionId:guid}/read")]
    public async Task<IActionResult> Read(
        Guid connectionId, [FromBody] ProviderChatReadDto read, CancellationToken ct)
    {
        var chatId = await ConversationChatIdAsync(connectionId, ct);
        if (chatId is null) return NotFound();

        await messages.MarkReadAsync(chatId.Value, new MarkMessagesReadRequestDto
        {
            ConnectionId = connectionId,
            ThroughSequence = read.ThroughSequence,
        }, ct);
        await publisher.RefreshConversationAsync(chatId.Value, connectionId);
        return NoContent();
    }

    /// <summary>Uploads one photo or PDF; the returned id goes into a send (kind Image or Pdf).</summary>
    [HttpPost("attachments")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(15 * 1024 * 1024)]
    public async Task<IActionResult> UploadAttachment(
        [FromForm] ChatAttachmentUploadForm form,
        [FromServices] IChatAttachmentService attachments,
        CancellationToken ct)
    {
        if (form.File is null || form.ConnectionId is null || string.IsNullOrWhiteSpace(form.Kind))
        {
            return Problem(statusCode: 400, title: "A conversation, a kind and a file are required.");
        }

        var chatId = await ConversationChatIdAsync(form.ConnectionId.Value, ct);
        if (chatId is null) return NotFound();

        try
        {
            await using var stream = form.File.OpenReadStream();
            var result = await attachments.UploadAsync(
                chatId.Value, form.ConnectionId.Value, form.Kind,
                new ProviderUpload(form.File.FileName, form.File.ContentType, form.File.Length, stream), ct);
            return StatusCode(StatusCodes.Status201Created, result);
        }
        catch (ChatAttachmentException error)
        {
            return Problem(statusCode: error.Status, title: error.Message);
        }
    }

    /// <summary>Reads an attachment from one of this business's conversations.</summary>
    [HttpGet("attachments/{attachmentId:guid}")]
    public async Task<IActionResult> DownloadAttachment(
        Guid attachmentId,
        [FromServices] IChatAttachmentService attachments,
        CancellationToken ct)
    {
        var owner = await OwnerAsync(ct);
        if (owner is null) return Forbid();
        var chatId = await chat.FindChatAccountAsync(owner.ProviderId, ct);
        if (chatId is null) return NotFound();

        try
        {
            var content = await attachments.OpenAsync(chatId.Value, attachmentId, ct);
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            return File(content.Content, content.MimeType);
        }
        catch (ChatAttachmentException error)
        {
            return Problem(statusCode: error.Status, title: error.Message);
        }
    }

    private Task<ProviderChatOwner?> OwnerAsync(CancellationToken ct) =>
        chat.GetOwnerAsync(ConnectMeApiAttribute.GetActor(User), ct);

    /// <summary>The business chat account, only when it is a participant of the conversation.</summary>
    private async Task<Guid?> ConversationChatIdAsync(Guid connectionId, CancellationToken ct)
    {
        var owner = await OwnerAsync(ct);
        if (owner is null) return null;

        var chatId = await chat.FindChatAccountAsync(owner.ProviderId, ct);
        if (chatId is null || !await chat.OwnsConversationAsync(chatId.Value, connectionId, ct)) return null;

        return chatId;
    }
}

public sealed record ProviderChatConversationDto(
    Guid ConnectionId,
    Guid TravelerId,
    string TravelerName,
    string? TravelerPhotoUrl,
    string? LastMessage,
    DateTime? LastMessageAt,
    int UnreadCount,
    bool IsBlocked,
    string? ServiceTitle);

public sealed record ProviderChatInboxDto(
    IReadOnlyList<ProviderChatConversationDto> Conversations,
    string? NextCursor,
    bool HasMore);

public sealed record ProviderChatUnreadDto(int Messages, int Conversations);

public sealed class ProviderChatSendDto
{
    [Required]
    public Guid? ClientMessageId { get; init; }

    [Required]
    public string Kind { get; init; } = string.Empty;

    [StringLength(2000)]
    public string? Text { get; init; }

    public List<Guid>? AttachmentIds { get; init; }

    public LocationPayloadDto? Location { get; init; }
}

public sealed class ProviderChatReadDto
{
    [Required]
    [Range(typeof(long), "1", "9223372036854775807")]
    public long? ThroughSequence { get; init; }
}
