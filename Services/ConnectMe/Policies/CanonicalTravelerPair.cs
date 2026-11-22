using System;
using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.Services.ConnectMe.Policies;

/// <summary>
/// Orders traveler identifiers using the same lowercase
/// GUID text ordering as the centralized SQL Server schema.
/// </summary>
public static class CanonicalTravelerPair
{
    public static (
        Guid UserLowId,
        Guid UserHighId) Order(
            Guid firstUserId,
            Guid secondUserId)
    {
        if (firstUserId == Guid.Empty ||
            secondUserId == Guid.Empty)
        {
            throw new ValidationException(
                "Valid traveler identifiers are required.");
        }

        if (firstUserId == secondUserId)
        {
            throw new ValidationException(
                "Traveler identifiers must be different.");
        }

        string first = firstUserId
            .ToString("D")
            .ToLowerInvariant();

        string second = secondUserId
            .ToString("D")
            .ToLowerInvariant();

        return string.CompareOrdinal(first, second) < 0
            ? (firstUserId, secondUserId)
            : (secondUserId, firstUserId);
    }
}
