using System;

namespace Solo_Mate_backend.DTOs.ConnectMe;

public sealed class ChatInboxDto
{
    public Guid ConnectionId { get; init; }

    public Guid TravelerId { get; init; }

    public string FullName { get; init; } = string.Empty;

    public string? ProfileImageUrl { get; init; }

    public string? LastMessage { get; init; }

    public DateTime? LastMessageAt { get; init; }

    public int UnreadCount { get; init; }

    public bool IsPinned { get; init; }

    public bool IsMuted { get; init; }

    public bool IsArchived { get; init; }

    public bool MarkedUnread { get; init; }

    public bool IsBlocked { get; init; }

    public byte[] Version { get; init; } = [];
}