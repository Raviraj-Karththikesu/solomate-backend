using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Solo_Mate_backend.DTOs.ConnectMe;
using Solo_Mate_backend.Interfaces.Services.ConnectMe;
using Solo_Mate_backend.Services.Authentication;
using Solo_Mate_backend.Services.ConnectMe;

namespace Solo_Mate_backend.Controllers.ConnectMe;

[NonController]
[ApiController]
[ConnectMeApi]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Authorize(Roles = AuthConstants.Roles.Traveler)]
[Route("api/v1/connect-me/chat")]
public sealed class ConnectMeMessagesController(
    IMessageService service,
    ConnectMeSignalRPublisher publisher) : ControllerBase
{
    private Guid Actor =>
        ConnectMeApiAttribute.GetActor(User);

    /// <summary>
    /// Uploads one photo or PDF for a conversation. The returned attachment id goes into
    /// POST messages (kind Image or Pdf). Only the uploader can attach it, only in that
    /// conversation, and only once.
    /// </summary>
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

        try
        {
            await using var stream = form.File.OpenReadStream();
            var result = await attachments.UploadAsync(
                Actor, form.ConnectionId.Value, form.Kind,
                new Solo_Mate_backend.Interfaces.Services.ServiceProviders.ProviderUpload(
                    form.File.FileName, form.File.ContentType, form.File.Length, stream),
                ct);

            return StatusCode(StatusCodes.Status201Created, result);
        }
        catch (ChatAttachmentException error)
        {
            return Problem(statusCode: error.Status, title: error.Message);
        }
    }

    /// <summary>Reads an attachment back; only the two participants of its conversation.</summary>
    [HttpGet("attachments/{attachmentId:guid}")]
    public async Task<IActionResult> DownloadAttachment(
        Guid attachmentId,
        [FromServices] IChatAttachmentService attachments,
        CancellationToken ct)
    {
        try
        {
            var content = await attachments.OpenAsync(Actor, attachmentId, ct);
            Response.Headers["X-Content-Type-Options"] = "nosniff";

            return File(content.Content, content.MimeType);
        }
        catch (ChatAttachmentException error)
        {
            return Problem(statusCode: error.Status, title: error.Message);
        }
    }

    [HttpGet("inbox")]
    public Task<ChatInboxPageDto> Inbox(
        [FromQuery] ChatInboxRequestDto request,
        CancellationToken ct) =>
        service.GetInboxAsync(Actor, request, ct);

    [HttpGet("connections/{connectionId:guid}/messages")]
    public Task<MessageHistoryPageDto> History(
        Guid connectionId,
        [FromQuery] MessageHistoryRequestDto request,
        CancellationToken ct) =>
        service.GetMessagesAsync(
            Actor, connectionId, request, ct);

    [HttpPost("messages")]
    public async Task<MessageResponseDto> Send(
        [FromBody] SendMessageRequestDto request,
        CancellationToken ct)
    {
        var actor = Actor;

        var result = await service.SendMessageAsync(
            actor, request, ct);

        await publisher.RefreshConversationAsync(
            actor, result.ConnectionId);

        return result;
    }

    [HttpPut("messages/{messageId:guid}")]
    public async Task<MessageResponseDto> Edit(
        Guid messageId,
        [FromBody] EditMessageRequestDto request,
        CancellationToken ct)
    {
        var actor = Actor;

        var result = await service.EditMessageAsync(
            actor, messageId, request, ct);

        await publisher.RefreshConversationAsync(
            actor, result.ConnectionId);

        return result;
    }

    [HttpPost("messages/{messageId:guid}/forward")]
    public async Task<MessageResponseDto> Forward(
        Guid messageId,
        [FromBody] ForwardMessageRequestDto request,
        CancellationToken ct)
    {
        var actor = Actor;

        var result = await service.ForwardMessageAsync(
            actor, messageId, request, ct);

        await publisher.RefreshConversationAsync(
            actor, result.ConnectionId);

        return result;
    }

    [HttpPost("messages/{messageId:guid}/delete-for-me")]
    public Task<MutationResultDto> DeleteForMe(
        Guid messageId,
        [FromBody] MutationOperationRequestDto request,
        CancellationToken ct) =>
        service.DeleteForMeAsync(
            Actor, messageId, request, ct);

    [HttpPost("receipts/delivered")]
    public async Task<IActionResult> Delivered(
        [FromBody] MessageReceiptRequestDto request,
        CancellationToken ct)
    {
        var actor = Actor;

        await service.MarkDeliveredAsync(
            actor, request, ct);

        await publisher.RefreshMessageAsync(
            actor, request.MessageId!.Value);

        return NoContent();
    }

    [HttpPost("receipts/read")]
    public async Task<IActionResult> Read(
        [FromBody] MarkMessagesReadRequestDto request,
        CancellationToken ct)
    {
        var actor = Actor;

        await service.MarkReadAsync(
            actor, request, ct);

        await publisher.RefreshConversationAsync(
            actor, request.ConnectionId!.Value);

        return NoContent();
    }

    [HttpPatch("connections/{connectionId:guid}/preferences")]
    public Task<ChatPreferencesResponseDto> Preferences(
        Guid connectionId,
        [FromBody] VersionedChatPreferencesRequestDto request,
        CancellationToken ct) =>
        service.UpdateChatPreferencesAsync(
            Actor, connectionId, request, ct);

    [HttpPost("connections/{connectionId:guid}/clear")]
    public Task<MutationResultDto> Clear(
        Guid connectionId,
        [FromBody] ChatMutationRequestDto request,
        CancellationToken ct) =>
        service.ClearChatAsync(
            Actor, connectionId, request, ct);

    [HttpPost("connections/{connectionId:guid}/delete")]
    public Task<MutationResultDto> Delete(
        Guid connectionId,
        [FromBody] ChatMutationRequestDto request,
        CancellationToken ct) =>
        service.DeleteChatAsync(
            Actor, connectionId, request, ct);

    [HttpGet("connections/{connectionId:guid}/changes")]
    public Task<ChangeFeedPageDto> Changes(
        Guid connectionId,
        [FromQuery] ChangeFeedRequestDto request,
        CancellationToken ct) =>
        service.GetChangesAsync(
            Actor, connectionId, request, ct);
}
public sealed class ChatAttachmentUploadForm
{
    public Guid? ConnectionId { get; init; }

    /// <summary>Image or Pdf.</summary>
    public string? Kind { get; init; }

    public IFormFile? File { get; init; }
}
