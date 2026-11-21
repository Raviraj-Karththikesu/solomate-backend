using System;
using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.DTOs.ConnectMe;

public sealed class ForwardMessageRequestDto
{
    [Required]
    public Guid? TargetConnectionId { get; init; }

    /// <summary>
    /// Stable identifier generated once per logical forward.
    /// Retries must reuse this identifier.
    /// </summary>
    [Required]
    public Guid? ClientMessageId { get; init; }
}