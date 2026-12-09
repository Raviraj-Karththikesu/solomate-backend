using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Solo_Mate_backend.DTOs.ConnectMe;
using Solo_Mate_backend.Interfaces.Services.ConnectMe;
using Solo_Mate_backend.Services.Authentication;
using Solo_Mate_backend.Services.ConnectMe;
using Solo_Mate_backend.Services.ConnectMe.Support;

namespace Solo_Mate_backend.Controllers.ConnectMe;

/// <summary>
/// Traveler side of "Report and Support". Returns the traveler's support conversation;
/// messages then use the normal Connect Me chat endpoints with that connection id.
/// </summary>
[NonController]
[ApiController]
[ConnectMeApi]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Authorize(Roles = AuthConstants.Roles.Traveler)]
[Route("api/v1/connect-me/support")]
public sealed class SupportChatController(SupportChatService support) : ControllerBase
{
    [HttpPost("conversation")]
    public async Task<SupportConversationDto> Conversation(CancellationToken ct)
    {
        var connectionId = await support.EnsureConversationAsync(
            ConnectMeApiAttribute.GetActor(User), ct);
        var supportId = await support.GetSupportAccountIdAsync(ct);
        return new SupportConversationDto(connectionId, supportId, SupportChatService.SupportDisplayName);
    }
}

/// <summary>
/// Admin side of "Report and Support": every administrator works the same shared
/// support inbox, acting as the support account.
/// </summary>
[NonController]
[ApiController]
[ConnectMeApi]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Authorize(Roles = AuthConstants.Roles.SystemAdministrator)]
[Route("api/v1/admin/support")]
public sealed class AdminSupportChatController(
    SupportChatService support,
    IMessageService messages,
    ConnectMeSignalRPublisher publisher) : ControllerBase
{
    [HttpGet("conversations")]
    public async Task<ChatInboxPageDto> Conversations(
        [FromQuery] ChatInboxRequestDto request, CancellationToken ct) =>
        await messages.GetInboxAsync(await support.GetSupportAccountIdAsync(ct), request, ct);

    [HttpGet("conversations/{connectionId:guid}/messages")]
    public async Task<MessageHistoryPageDto> Messages(
        Guid connectionId, [FromQuery] MessageHistoryRequestDto request, CancellationToken ct) =>
        await messages.GetMessagesAsync(await support.GetSupportAccountIdAsync(ct), connectionId, request, ct);

    [HttpPost("conversations/{connectionId:guid}/messages")]
    public async Task<MessageResponseDto> Send(
        Guid connectionId, [FromBody] AdminSupportReplyDto reply, CancellationToken ct)
    {
        var supportId = await support.GetSupportAccountIdAsync(ct);
        var result = await messages.SendMessageAsync(supportId, new SendMessageRequestDto
        {
            ConnectionId = connectionId,
            ClientMessageId = reply.ClientMessageId,
            Kind = "Text",
            Text = reply.Text,
        }, ct);
        await publisher.RefreshConversationAsync(supportId, connectionId);
        return result;
    }

    [HttpPost("conversations/{connectionId:guid}/read")]
    public async Task<IActionResult> Read(
        Guid connectionId, [FromBody] AdminSupportReadDto read, CancellationToken ct)
    {
        var supportId = await support.GetSupportAccountIdAsync(ct);
        await messages.MarkReadAsync(supportId, new MarkMessagesReadRequestDto
        {
            ConnectionId = connectionId,
            ThroughSequence = read.ThroughSequence,
        }, ct);
        await publisher.RefreshConversationAsync(supportId, connectionId);
        return NoContent();
    }
}

public sealed record SupportConversationDto(Guid ConnectionId, Guid SupportUserId, string DisplayName);

public sealed class AdminSupportReplyDto
{
    [Required]
    public Guid? ClientMessageId { get; init; }

    [Required]
    [StringLength(2000, MinimumLength = 1)]
    public string Text { get; init; } = string.Empty;
}

public sealed class AdminSupportReadDto
{
    [Required]
    [Range(typeof(long), "1", "9223372036854775807")]
    public long? ThroughSequence { get; init; }
}
