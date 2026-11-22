using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.DTOs.ConnectMe;

public sealed class ChatInboxRequestDto
{
    public string? Cursor { get; init; }

    [Range(1, 50)]
    public int Limit { get; init; } = 20;

    public bool? IsArchived { get; init; }
}