using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.DTOs.TripPlanning;

public sealed class AttractionSearchRequest : IValidatableObject
{
    [Required]
    public Guid? DistrictId { get; init; }

    public Guid[]? InterestIds { get; init; }

    [StringLength(140)]
    public string? Search { get; init; }

    [Required]
    public double? RadiusKm { get; init; }

    [Required]
    [Range(-90.0, 90.0)]
    public double? StartLat { get; init; }

    [Required]
    [Range(-180.0, 180.0)]
    public double? StartLng { get; init; }

    [Range(1, int.MaxValue)]
    public int Page { get; init; } = 1;

    [Range(1, 100)]
    public int PageSize { get; init; } = 20;

    public IEnumerable<ValidationResult> Validate(
        ValidationContext validationContext)
    {
        if (DistrictId == Guid.Empty)
        {
            yield return new ValidationResult(
                "DistrictId must not be empty.",
                new[] { nameof(DistrictId) });
        }

        if (RadiusKm.HasValue &&
            (!double.IsFinite(RadiusKm.Value) ||
             RadiusKm.Value <= 0))
        {
            yield return new ValidationResult(
                "RadiusKm must be a positive finite number.",
                new[] { nameof(RadiusKm) });
        }

        if (StartLat.HasValue &&
            !double.IsFinite(StartLat.Value))
        {
            yield return new ValidationResult(
                "Latitude must be a finite number.",
                new[] { nameof(StartLat) });
        }

        if (StartLng.HasValue &&
            !double.IsFinite(StartLng.Value))
        {
            yield return new ValidationResult(
                "Longitude must be a finite number.",
                new[] { nameof(StartLng) });
        }

        if (InterestIds is not null)
        {
            foreach (var interestId in InterestIds)
            {
                if (interestId == Guid.Empty)
                {
                    yield return new ValidationResult(
                        "Interest identifiers must not be empty.",
                        new[] { nameof(InterestIds) });
                }
            }
        }
    }
}
