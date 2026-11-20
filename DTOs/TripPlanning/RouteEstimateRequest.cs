using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.DTOs.TripPlanning;

public sealed class RouteEstimateRequest : IValidatableObject
{
    [Required]
    public Guid? DistrictId { get; init; }

    [Required]
    public LocationInputDto? Origin { get; init; }

    [Required]
    public LocationInputDto? Destination { get; init; }

    [Required]
    public DateOnly? StartDate { get; init; }

    [Required]
    public DateOnly? EndDate { get; init; }

    [Required]
    [StringLength(20)]
    public string? TravelMode { get; init; }

    [Required]
    [MinLength(1)]
    public StopSelectionDto?[]? Stops { get; init; }

    public bool PreserveManualOrder { get; init; } = true;

    public DateTimeOffset? TravelStartAtUtc { get; init; }

    public IEnumerable<ValidationResult> Validate(
        ValidationContext validationContext)
    {
        if (DistrictId == Guid.Empty)
        {
            yield return new ValidationResult(
                "DistrictId must be a non-empty identifier.",
                new[] { nameof(DistrictId) });
        }

        if (StartDate is { } startDate &&
            EndDate is { } endDate &&
            endDate < startDate)
        {
            yield return new ValidationResult(
                "EndDate must be on or after StartDate.",
                new[] { nameof(EndDate) });
        }

        if (!PreserveManualOrder)
        {
            yield return new ValidationResult(
                "Automatic route optimization is not supported.",
                new[] { nameof(PreserveManualOrder) });
        }

        if (Stops is not null)
        {
            var selectedAttractions = new HashSet<Guid>();

            for (var index = 0; index < Stops.Length; index++)
            {
                var stop = Stops[index];

                if (stop is null)
                {
                    yield return new ValidationResult(
                        "Each stop must contain an attraction.",
                        new[] { $"{nameof(Stops)}[{index}]" });

                    continue;
                }

                if (stop.AttractionId is Guid attractionId &&
                    attractionId != Guid.Empty &&
                    !selectedAttractions.Add(attractionId))
                {
                    yield return new ValidationResult(
                        "Duplicate attractions are not allowed.",
                        new[] { $"{nameof(Stops)}[{index}].AttractionId" });
                }
            }
        }
    }
}
