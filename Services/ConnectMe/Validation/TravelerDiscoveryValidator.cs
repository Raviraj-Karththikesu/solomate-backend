using System;
using System.Linq;
using System.ComponentModel.DataAnnotations;
using Solo_Mate_backend.DTOs.ConnectMe;

namespace Solo_Mate_backend.Services.ConnectMe.Validation;

public static class TravelerDiscoveryValidator
{
    public static void ValidateSearch(
        Guid currentUserId,
        TravelerSearchRequestDto request)
    {
        ArgumentNullException.ThrowIfNull(request);

        ConnectMeValidator.ValidateId(
            currentUserId, nameof(currentUserId));

        ConnectMeValidator.ValidatePagination(
            request.Limit);

        ValidateOptionalText(
            request.SearchTerm, 100, "Search term");

        ValidateOptionalText(
            request.Country, 100, "Country");

        if (request.InterestIds is null)
        {
            throw new ValidationException(
                "Interest IDs cannot be null.");
        }

        if (request.InterestIds.Any(
            id => id == Guid.Empty))
        {
            throw new ValidationException(
                "Invalid interest identifier.");
        }

        if (request.InterestIds.Distinct().Count()
            != request.InterestIds.Count)
        {
            throw new ValidationException(
                "Duplicate interest identifiers are not allowed.");
        }

        if (request.TripId.HasValue)
        {
            ConnectMeValidator.ValidateId(
                request.TripId,
                nameof(request.TripId));
        }

        if (request.MinimumMatchPercentage.HasValue)
        {
            int percentage =
                request.MinimumMatchPercentage.Value;

            if (percentage < 0 || percentage > 100)
            {
                throw new ValidationException(
                    "Match percentage must be between 0 and 100.");
            }
        }
    }

    public static void ValidateTravelerProfile(
        Guid currentUserId,
        Guid travelerId)
    {
        ConnectMeValidator.ValidateId(
            currentUserId, nameof(currentUserId));

        ConnectMeValidator.ValidateId(
            travelerId, nameof(travelerId));

        ConnectMeValidator.ValidateDifferentUsers(
            currentUserId, travelerId);
    }

    private static void ValidateOptionalText(
        string? value,
        int maximumLength,
        string fieldName)
    {
        if (value == null)
        {
            return;
        }

        if (value.Length > maximumLength)
        {
            throw new ValidationException(
                $"{fieldName} cannot exceed {maximumLength} characters.");
        }
    }
}