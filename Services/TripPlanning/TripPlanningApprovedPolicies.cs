using System;
using System.ComponentModel.DataAnnotations;

namespace Solo_Mate_backend.Services.TripPlanning;

// Approved policy values for review. This class does not activate the module.
public static class TripPlanningApprovedPolicies
{
    public const int MaxTripDays = 7;

    public static TripWritePolicy CreateWritePolicy() => new(
        InitialTripStatus: "Saved",
        InitialStopStatus: "Pending",
        AllowedTravelModes: Array.AsReadOnly(new[] { "DRIVE" }),
        EditableStatuses: Array.AsReadOnly(new[] { "Draft", "Saved" }),
        AllowReplaceItineraryChildren: true,
        // Keep disabled until explicit consent and private-GPS protections
        // have been verified and implemented end-to-end.
        AllowGpsStorage: false);

    // Do not register until lifecycle dependency checks are implemented.
    public static TripLifecyclePolicy CreateLifecyclePolicy() => new(
        AllowCancelInProgress: true,
        DeletableStatuses: Array.AsReadOnly(new[] { "Draft", "Saved", "Cancelled" }));

    public static SchedulingOptions CreateSchedulingOptions() => new(
        DailyStart: new TimeOnly(8, 0),
        DailyEnd: new TimeOnly(18, 0),
        BreakAfterActivityMinutes: 120,
        BreakMinutes: 15,
        MaxTripDays: MaxTripDays,
        // A previous attraction is not an approved accommodation location.
        // Keep this off until the overnight contract is verified.
        AllowOvernightAtPreviousStop: false);

    public static void ValidateDuration(DateOnly startDate, DateOnly endDate)
    {
        int inclusiveDays = endDate.DayNumber - startDate.DayNumber + 1;
        if (inclusiveDays < 1 || inclusiveDays > MaxTripDays)
        {
            throw new ValidationException(
                "A trip must span between 1 and 7 calendar days, inclusive.");
        }
    }
}
