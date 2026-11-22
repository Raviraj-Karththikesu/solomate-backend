using System.Collections.Generic;

namespace Solo_Mate_backend.DTOs.ConnectMe;

public sealed class ChangeFeedPageDto
{
    public IReadOnlyList<ConversationChangeDto> Items
    { get; init; } = new List<ConversationChangeDto>();

    public string? NextCursor { get; init; }

    public bool ResetRequired { get; init; }
}