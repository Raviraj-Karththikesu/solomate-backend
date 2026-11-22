using System;
using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.Services.TripPlanning;

internal static class TripDateRules
{
    internal static void ValidateNewTripStart(DateOnly startDate)
    {
        var sriLankaToday = DateOnly.FromDateTime(
            DateTimeOffset.UtcNow
                .ToOffset(TimeSpan.FromMinutes(330))
                .DateTime);

        if (startDate < sriLankaToday)
        {
            throw new ValidationException(
                "A new trip cannot start in the past.");
        }
    }
}
