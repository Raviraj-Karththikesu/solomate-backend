using System;
using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.DTOs.ConnectMe;

public sealed class ForwardMessageRequestDto
{
    [Required]
    public Guid? TargetConnectionId { get; init; }

    [Required]
    public Guid? ClientMessageId { get; init; }
}