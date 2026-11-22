using System;
using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.DTOs.ConnectMe;

public sealed class CreateConnectionRequestDto
{
    [Required(ErrorMessage = "Recipient ID is required.")]
    public Guid? RecipientId { get; init; }
}
