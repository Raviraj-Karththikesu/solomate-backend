using System.ComponentModel.DataAnnotations;
using Solo_Mate_backend.DTOs.TripPlanning;
using Solo_Mate_backend.Helpers;
using Solo_Mate_backend.Services.TripPlanning.GoogleMaps;
using Solo_Mate_backend.Interfaces.Repositories;

namespace Solo_Mate_backend.Services.TripPlanning;

public sealed class TripWriteValidator
{
    private readonly ITripWriteCatalogueRepository
        _catalogueRepository;

    public TripWriteValidator(
        ITripWriteCatalogueRepository catalogueRepository)
    {
        _catalogueRepository = catalogueRepository;
    }

    public async Task ValidateAsync(
        TripWriteRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        cancellationToken.ThrowIfCancellationRequested();

        var errors = new List<string>();

        // Validate the main trip request.

        ValidateObject(
            request,
            "Trip",
            errors);

        // Validate nested location objects.

        ValidateLocation(
            request.StartPoint,
            "StartPoint",
            errors);

        ValidateLocation(
            request.Destination,
            "Destination",
            errors);

        // Validate every selected attraction.

        if (request.Stops is not null)
        {
            for (int index = 0;
                 index < request.Stops.Length;
                 index++)
            {
                cancellationToken
                    .ThrowIfCancellationRequested();

                var stop = request.Stops[index];

                if (stop is null)
                {
                    errors.Add(
                        $"Stops[{index}] is required.");

                    continue;
                }

                ValidateObject(
                    stop,
                    $"Stops[{index}]",
                    errors);
            }
        }

        // Explicit concurrency token validation.

        if (request is UpdateTripRequest updateRequest)
        {
            if (updateRequest.RowVersion is null ||
                updateRequest.RowVersion.Length != 8)
            {
                errors.Add(
                    "RowVersion must contain exactly 8 bytes.");
            }
        }

        // Reject invalid input before querying the database.

        ThrowIfInvalid(errors);

        Guid districtId =
            request.DistrictId.GetValueOrDefault();

        foreach (var stop in request.Stops!)
        {
            if (stop!.GooglePlaceId is not null &&
                (!GoogleDraftReference.IsValidPlaceId(stop.GooglePlaceId) ||
                 GoogleDraftReference.Create(districtId, stop.GooglePlaceId) != stop.AttractionId))
                errors.Add("Invalid Google place reference. Select the place again.");
        }
        ThrowIfInvalid(errors);
        var attractionIds = request.Stops!
            .Where(stop => stop!.GooglePlaceId is null)
            .Select(stop =>
                stop!.AttractionId.GetValueOrDefault())
            .Distinct()
            .ToArray();

        var interestIds = request.InterestIds?
            .Distinct()
            .ToArray() ?? Array.Empty<Guid>();

        // Validate existing shared catalogue records.

        var catalogueResult =
            await _catalogueRepository.ValidateAsync(
                districtId,
                attractionIds,
                interestIds,
                cancellationToken);

        if (!catalogueResult.DistrictExists)
        {
            errors.Add(
                "The selected district is unavailable.");
        }

        if (catalogueResult.InvalidAttractionIds.Count > 0)
        {
            errors.Add(
                "One or more selected attractions " +
                "are invalid or unavailable.");
        }

        if (catalogueResult.InvalidInterestIds.Count > 0)
        {
            errors.Add(
                "One or more selected interests " +
                "are invalid or unavailable.");
        }

        ThrowIfInvalid(errors);
    }

    private static void ValidateLocation(
        LocationInputDto? location,
        string fieldName,
        List<string> errors)
    {
        if (location is null)
        {
            errors.Add(
                $"{fieldName} is required.");

            return;
        }

        ValidateObject(
            location,
            fieldName,
            errors);

        if (location.Source != "manual" &&
            location.Source != "gps")
        {
            errors.Add(
                $"{fieldName} must use manual or gps source.");
        }

        if (location.Source == "gps")
        {
            errors.Add(
                $"{fieldName}: Private GPS trip storage is not enabled in this release.");
        }

        if (!location.Latitude.HasValue ||
            !location.Longitude.HasValue)
        {
            errors.Add(
                $"{fieldName} coordinates are required.");

            return;
        }

        bool validCoordinates =
            DistanceCalculator.IsValidCoordinates(
                location.Latitude.Value,
                location.Longitude.Value);

        if (!validCoordinates)
        {
            errors.Add(
                $"{fieldName} contains invalid coordinates.");
        }
    }

    private static void ValidateObject(
        object value,
        string fieldName,
        List<string> errors)
    {
        var results =
            new List<ValidationResult>();

        Validator.TryValidateObject(
            value,
            new ValidationContext(value),
            results,
            validateAllProperties: true);

        foreach (var result in results)
        {
            string message =
                result.ErrorMessage ??
                "Invalid value.";

            errors.Add(
                $"{fieldName}: {message}");
        }
    }

    private static void ThrowIfInvalid(
        List<string> errors)
    {
        if (errors.Count == 0)
        {
            return;
        }

        throw new ValidationException(
            string.Join(
                " ",
                errors.Distinct()));
    }
}
