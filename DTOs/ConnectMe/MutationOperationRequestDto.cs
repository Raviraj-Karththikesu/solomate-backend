using System;
using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.DTOs.ConnectMe;

public sealed class MutationOperationRequestDto
{
    [Required(ErrorMessage = "Operation ID is required.")]
    public Guid? OperationId { get; init; }
}