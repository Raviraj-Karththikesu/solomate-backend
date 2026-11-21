using System;
using System.ComponentModel.DataAnnotations;
using Solo_Mate_backend.DTOs.ConnectMe;

namespace Solo_Mate_backend.Services.ConnectMe.Validation;

public static class TravelerReviewValidator
{
    public static void ValidateCreateReview(
        Guid currentUserId,
        CreateTravelerReviewRequestDto request)
    {
        ArgumentNullException.ThrowIfNull(request);

        ConnectMeValidator.ValidateId(
            currentUserId, nameof(currentUserId));

        ConnectMeValidator.ValidateId(
            request.TripId, nameof(request.TripId));

        ConnectMeValidator.ValidateId(
            request.RevieweeId, nameof(request.RevieweeId));

        ConnectMeValidator.ValidateDifferentUsers(
            currentUserId, request.RevieweeId!.Value);

        if (!request.Rating.HasValue)
        {
            throw new ValidationException(
                "Rating is required.");
        }

        if (request.Comment?.Length > 500)
        {
            throw new ValidationException(
                "Review comment cannot exceed 500 characters.");
        }
    }

    public static void ValidateReviewSearch(
        Guid currentUserId,
        Guid travelerId,
        int limit)
    {
        ConnectMeValidator.ValidateId(
            currentUserId, nameof(currentUserId));

        ConnectMeValidator.ValidateId(
            travelerId, nameof(travelerId));

        ConnectMeValidator.ValidatePagination(limit);
    }
}