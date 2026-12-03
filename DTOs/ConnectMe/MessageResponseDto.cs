using System;
using System.Collections.Generic;

namespace Solo_Mate_backend.DTOs.ConnectMe;

public sealed class MessageResponseDto
{
    public Guid MessageId { get; init; }

    public Guid ConnectionId { get; init; }

    public Guid SenderId { get; init; }

    public Guid ClientMessageId { get; init; }

    public long Sequence { get; init; }

    public string Kind { get; init; } = string.Empty;

    public string? Text { get; init; }

    public List<MessageAttachmentDto> Attachments { get; init; } = new();

    public LocationPayloadDto? Location { get; init; }

    public ContactPayloadDto? Contact { get; init; }

    public TripSharePayloadDto? TripShare { get; init; }

    public Guid? ReplyToMessageId { get; init; }

    public DateTime SentAt { get; init; }

    public DateTime? DeliveredAt { get; init; }

    public DateTime? ReadAt { get; init; }

    public DateTime? EditedAt { get; init; }

    public bool IsDeleted { get; init; }

    public byte[] Version { get; init; } = [];

    public bool IsForwarded { get; init; }
}