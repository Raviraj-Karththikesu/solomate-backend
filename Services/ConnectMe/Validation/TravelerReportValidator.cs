using System;
using System.Linq;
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

        if (request.Description?.Length > 1000)
        {
            throw new ValidationException(
                "Report description cannot exceed 1000 characters.");
        }

        if (request.EvidenceMessageIds == null)
        {
            throw new ValidationException(
                "Evidence message list cannot be null.");
        }

        if (request.EvidenceMessageIds.Any(
            id => id == Guid.Empty))
        {
            throw new ValidationException(
                "Invalid evidence message identifier.");
        }

        if (request.EvidenceMessageIds.Distinct().Count()
            != request.EvidenceMessageIds.Count)
        {
            throw new ValidationException(
                "Duplicate evidence messages are not allowed.");
        }
    }
}