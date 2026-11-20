using System.Collections.Generic;

namespace Solo_Mate_backend.DTOs.ConnectMe;

public sealed class ChatInboxPageDto
{
    public IReadOnlyList<ChatInboxDto> Conversations
    { get; init; } = new List<ChatInboxDto>();

    public string? NextCursor { get; init; }

    public bool HasMore { get; init; }
}