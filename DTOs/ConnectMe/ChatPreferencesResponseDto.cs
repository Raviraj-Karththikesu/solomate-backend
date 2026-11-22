using System;

namespace Solo_Mate_backend.DTOs.ConnectMe;

public sealed class ChatPreferencesResponseDto
{
    public Guid ConnectionId { get; init; }

    public bool IsPinned { get; init; }

    public bool IsMuted { get; init; }

    public bool IsArchived { get; init; }

    public bool MarkedUnread { get; init; }

    public byte[] Version { get; init; } = [];
}