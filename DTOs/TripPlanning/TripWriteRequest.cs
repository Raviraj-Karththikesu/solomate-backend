using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.DTOs.TripPlanning;

public abstract class TripWriteRequest : IValidatableObject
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
    [StringLength(20)]
    public string? TravelMode { get; init; } = "DRIVE";

    [Required]
    [MinLength(1)]
    public TripSaveStopDto?[]? Stops { get; init; }

    public Guid[]? InterestIds { get; init; }

    public IEnumerable<ValidationResult> Validate(
        ValidationContext validationContext)
    {
        if (string.IsNullOrWhiteSpace(Title))
        {
            yield return new ValidationResult(
                "Trip title is required.",
                new[] { nameof(Title) });
        }

        if (DistrictId == Guid.Empty)
        {
            yield return new ValidationResult(
                "DistrictId must not be empty.",
                new[] { nameof(DistrictId) });
        }

        if (!string.Equals(TravelMode?.Trim(), "DRIVE", StringComparison.OrdinalIgnoreCase))
        {
            yield return new ValidationResult(
                "Only DRIVE travel mode is enabled.",
                new[] { nameof(TravelMode) });
        }

        int? totalDays = null;

        if (StartDate.HasValue && EndDate.HasValue)
        {
            if (EndDate.Value < StartDate.Value)
            {
                yield return new ValidationResult(
                    "EndDate must be on or after StartDate.",
                    new[] { nameof(EndDate) });
            }
            else
            {
                totalDays =
                    EndDate.Value.DayNumber -
                    StartDate.Value.DayNumber + 1;

                if (totalDays.Value > 7)
                {
                    yield return new ValidationResult(
                        "A trip cannot exceed seven calendar days.",
                        new[] { nameof(EndDate) });
                }
            }
        }

        if (Stops is null || Stops.Length == 0)
        {
            yield return new ValidationResult(
                "At least one attraction is required.",
                new[] { nameof(Stops) });
        }
        else
        {
            var attractionIds = new HashSet<Guid>();

            var positions =
                new HashSet<(int Day, int Order)>();

            for (int index = 0;
                 index < Stops.Length;
                 index++)
            {
                var stop = Stops[index];

                if (stop is null)
                {
                    yield return new ValidationResult(
                        "Invalid attraction selection.",
                        new[] { $"Stops[{index}]" });

                    continue;
                }

                if (stop.AttractionId is Guid attractionId &&
                    attractionId != Guid.Empty &&
                    !attractionIds.Add(attractionId))
                {
                    yield return new ValidationResult(
                        "Duplicate attractions are not allowed.",
                        new[]
                        {
                            $"Stops[{index}].AttractionId"
                        });
                }

                if (stop.DayNumber is int day &&
                    totalDays.HasValue &&
                    day > totalDays.Value)
                {
                    yield return new ValidationResult(
                        "The assigned day is outside the trip dates.",
                        new[]
                        {
                            $"Stops[{index}].DayNumber"
                        });
                }

                if (stop.DayNumber is int dayNumber &&
                    stop.SortOrder is int sortOrder &&
                    dayNumber > 0 &&
                    sortOrder > 0 &&
                    !positions.Add((dayNumber, sortOrder)))
                {
                    yield return new ValidationResult(
                        "Duplicate stop order within the same day.",
                        new[]
                        {
                            $"Stops[{index}].SortOrder"
                        });
                }
            }
        }

        if (InterestIds is not null)
        {
            var interests = new HashSet<Guid>();

            foreach (var interestId in InterestIds)
            {
                if (interestId == Guid.Empty)
                {
                    yield return new ValidationResult(
                        "Interest identifiers must not be empty.",
                        new[] { nameof(InterestIds) });
                }
                else if (!interests.Add(interestId))
                {
                    yield return new ValidationResult(
                        "Duplicate interests are not allowed.",
                        new[] { nameof(InterestIds) });
                }
            }
        }
    }
}
