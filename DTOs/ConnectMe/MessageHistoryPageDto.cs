using System.Collections.Generic;

namespace Solo_Mate_backend.DTOs.ConnectMe;

public sealed class MessageHistoryPageDto
{
    public IReadOnlyList<MessageResponseDto> Messages
    { get; init; } = new List<MessageResponseDto>();

    public string? NextCursor { get; init; }

    public bool HasMore { get; init; }
}