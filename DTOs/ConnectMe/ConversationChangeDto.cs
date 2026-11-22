using System;

namespace Solo_Mate_backend.DTOs.ConnectMe;

public sealed class ConversationChangeDto
{
    public Guid ChangeId { get; init; }

    public Guid ConnectionId { get; init; }

    public string EventType { get; init; } = string.Empty;

    public Guid? MessageId { get; init; }

    public MessageResponseDto? Message { get; init; }

    public DateTime CreatedAt { get; init; }
}