using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.DTOs.TripPlanning;

public sealed class StopSelectionDto : IValidatableObject
{
    [Required]
    public Guid? AttractionId { get; init; }

    // Present only for live Google draft stops. AttractionId is a preview
    // correlation identifier in this case, not a stored catalogue identifier.
    [StringLength(512)]
    public string? GooglePlaceId { get; init; }

    [Required]
    [Range(1, int.MaxValue, ErrorMessage = "VisitMinutes must be positive.")]
    public int? VisitMinutes { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (AttractionId == Guid.Empty)
        {
            yield return new ValidationResult(
                "AttractionId must be a non-empty identifier.",
                new[] { nameof(AttractionId) });
        }
    }
}
