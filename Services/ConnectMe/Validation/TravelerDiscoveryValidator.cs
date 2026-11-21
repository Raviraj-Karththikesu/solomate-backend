using System;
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

        ValidateOptionalText(
            request.Interest, 100, "Interest");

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