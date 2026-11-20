using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.DTOs.TripPlanning;

public sealed class UpdateTripRequest : IValidatableObject
{
    [Required]
    [StringLength(140)]
    public string? Title { get; init; }

    [Required]
    public Guid? DistrictId { get; init; }

    [Required]
    public LocationInputDto? StartPoint { get; init; }

    [Required]
    public LocationInputDto? Destination { get; init; }

    [Required]
    public DateOnly? StartDate { get; init; }

    [Required]
    public DateOnly? EndDate { get; init; }

    [Required]
    [MinLength(1)]
    public StopSelectionDto?[]? Stops { get; init; }

    public Guid[]? InterestIds { get; init; }

    [Required]
    [MinLength(8)]
    [MaxLength(8)]
    public byte[]? RowVersion { get; init; }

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

        if (Stops is not null)
        {
            for (var index = 0; index < Stops.Length; index++)
            {
                if (Stops[index] is null)
                {
                    yield return new ValidationResult(
                        "Each stop must contain an attraction selection.",
                        new[] { $"{nameof(Stops)}[{index}]" });
                }
            }
        }

        if (InterestIds is not null)
        {
            for (var index = 0;
                 index < InterestIds.Length;
                 index++)
            {
                if (InterestIds[index] == Guid.Empty)
                {
                    yield return new ValidationResult(
                        "Each interest must have a non-empty identifier.",
                        new[] { $"{nameof(InterestIds)}[{index}]" });
                }
            }
        }
    }
}
