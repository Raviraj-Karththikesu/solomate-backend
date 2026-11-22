using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.DTOs.ConnectMe;

/// <summary>
/// Proposed CM-09 contract pending compatibility review.
/// Not connected to a runtime endpoint.
/// </summary>
public sealed class DeleteForEveryoneRequestDto : IValidatableObject
{
    [Required]
    public Guid? OperationId { get; init; }

    [Required]
    [MinLength(8)]
    [MaxLength(8)]
    public byte[] ExpectedVersion { get; init; }
        = Array.Empty<byte>();

    public IEnumerable<ValidationResult> Validate(
        ValidationContext validationContext)
    {
        if (OperationId == Guid.Empty)
        {
            yield return new ValidationResult(
                "Operation ID must not be empty.",
                new[] { nameof(OperationId) });
        }
    }
}
