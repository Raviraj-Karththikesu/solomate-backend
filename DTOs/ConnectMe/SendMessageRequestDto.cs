using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.DTOs.ConnectMe;

public sealed class SendMessageRequestDto
{
    [Required]
    public Guid? ConnectionId { get; init; }

    [Required]
    public Guid? ClientMessageId { get; init; }

    [Required]
    public string Kind { get; init; } = string.Empty;

    [StringLength(2000)]
    public string? Text { get; init; }

    public List<Guid> AttachmentIds { get; init; } = new();

    public Guid? ReplyToMessageId { get; init; }

    public LocationPayloadDto? Location { get; init; }

    public ContactPayloadDto? Contact { get; init; }

    /// <summary>The sender's own saved trip, for kind TripShare.</summary>
    public Guid? TripId { get; init; }
}