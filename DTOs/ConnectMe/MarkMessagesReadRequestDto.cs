using System;
using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.DTOs.ConnectMe;

public sealed class MarkMessagesReadRequestDto
{
    [Required]
    public Guid? ConnectionId { get; init; }

    [Required]
    [Range(typeof(long), "1", "9223372036854775807")]
    public long? ThroughSequence { get; init; }
}