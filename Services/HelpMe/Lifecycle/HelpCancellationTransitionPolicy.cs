using Solo_Mate_backend.Services.HelpMe.Cancellation;

namespace Solo_Mate_backend.Services.HelpMe.Lifecycle;

/// <summary>
/// Explicit cancellation transition path.
///
/// Generic lifecycle transitions must not bypass
/// cancellation authorization or transactional closure.
/// </summary>
public static class HelpCancellationTransitionPolicy
{
    public static bool CanCancel(
        HelpCancellationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var decision =
            HelpCancellationPolicy.Evaluate(context);

        if (!decision.IsAllowed)
        {
            return false;
        }

        if (!CanTransitionRequestToCancelled(
                context.Request.Status))
        {
            return false;
        }

        if (decision.NewRequestStatus !=
            HelpRequestStatus.Cancelled)
        {
            return false;
        }

        if (context.Assignment is null)
        {
            return decision.NewAssignmentStatus is null &&
                   !decision.MustReleaseHelperAllocation;
        }

        return CanTransitionAssignmentToCancelled(
                   context.Assignment.Status) &&
               decision.NewAssignmentStatus ==
                   AssignmentStatus.Cancelled &&
               decision.MustReleaseHelperAllocation &&
               decision.MustStopLocationSharing &&
               decision.MustWithdrawPendingOffers &&
               decision.MustRecordHistory &&
               decision.MustGenerateNotificationEvents &&
               decision.MustPersistIdempotencyResult &&
               !decision.CanAutomaticallyReassign;
    }

    private static bool CanTransitionRequestToCancelled(
        HelpRequestStatus currentStatus)
    {
        return currentStatus is
            HelpRequestStatus.Searching or
            HelpRequestStatus.WaitingAcceptance or
            HelpRequestStatus.Accepted or
            HelpRequestStatus.OnTheWay or
            HelpRequestStatus.Arrived;
    }

    private static bool CanTransitionAssignmentToCancelled(
        AssignmentStatus currentStatus)
    {
        return currentStatus is
            AssignmentStatus.Assigned or
            AssignmentStatus.OnTheWay or
            AssignmentStatus.Arrived;
    }
}
