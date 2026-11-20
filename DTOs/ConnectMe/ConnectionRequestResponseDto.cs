using System;

namespace Solo_Mate_backend.DTOs.ConnectMe;

public sealed class ConnectionRequestResponseDto
{
    public Guid RequestId { get; init; }

    public Guid SenderId { get; init; }

    public string SenderName { get; init; } = string.Empty;

    public Guid RecipientId { get; init; }

    public string RecipientName { get; init; } = string.Empty;

    public string Status { get; init; } = string.Empty;

    public DateTime CreatedAt { get; init; }

    public DateTime? RespondedAt { get; init; }

    public byte[] Version { get; init; } = [];
}