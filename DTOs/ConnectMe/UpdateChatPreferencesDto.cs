using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.DTOs.ConnectMe;

public sealed class UpdateChatPreferencesDto
{
    public bool? IsPinned { get; init; }

    public bool? IsMuted { get; init; }

    public bool? IsArchived { get; init; }

    public bool? MarkedUnread { get; init; }

    [Required]
    [MinLength(8)]
    [MaxLength(8)]
    public byte[] ExpectedVersion { get; init; } = [];
}