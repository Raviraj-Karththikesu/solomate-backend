using System;
using System.ComponentModel.DataAnnotations;
using Solo_Mate_backend.DTOs.ConnectMe;

namespace Solo_Mate_backend.Services.ConnectMe.Validation;

public static class TravelerReportValidator
{
    public static void ValidateReport(
        Guid currentUserId,
        ReportTravelerRequestDto request)
    {
        ArgumentNullException.ThrowIfNull(request);

        ConnectMeValidator.ValidateId(
            currentUserId, nameof(currentUserId));

        ConnectMeValidator.ValidateId(
            request.TravelerId,
            nameof(request.TravelerId));

        ConnectMeValidator.ValidateDifferentUsers(
            currentUserId,
            request.TravelerId!.Value);

        if (string.IsNullOrWhiteSpace(request.Category))
        {
            throw new ValidationException(
                "Report category is required.");
        }

        if (request.Category.Length > 80)
        {
            throw new ValidationException(
                "Report category cannot exceed 80 characters.");
        }

        if (request.Description?.Length > 1000)
        {
            throw new ValidationException(
                "Report description cannot exceed 1000 characters.");
        }

        if (request.MessageId.HasValue)
        {
            ConnectMeValidator.ValidateId(
                request.MessageId,
                nameof(request.MessageId));
        }
    }
}
