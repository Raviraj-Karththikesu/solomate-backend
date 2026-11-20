using System;
using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.DTOs.ConnectMe;

public sealed class MessageReceiptRequestDto
{
    [Required]
    public Guid? MessageId { get; init; }
}