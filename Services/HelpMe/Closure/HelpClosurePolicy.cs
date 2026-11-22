using Solo_Mate_backend.Services.HelpMe.Lifecycle;

namespace Solo_Mate_backend.Services.HelpMe.Closure;

public static class HelpClosurePolicy
{
    public static HelpClosureDecision Evaluate(
        HelpClosureContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (context.RequestId == Guid.Empty ||
            !Enum.IsDefined(context.RequestStatus))
        {
            return Invalid("INVALID_REQUEST_STATE");
        }

        var hasAssignment =
            context.AssignmentId.HasValue;

        if (context.AssignmentId == Guid.Empty)
        {
            return Invalid("INVALID_ASSIGNMENT_ID");
        }

        if (hasAssignment !=
            context.CurrentAssignmentStatus.HasValue)
        {
            return Invalid(
                "INCOMPLETE_ASSIGNMENT_RELATIONSHIP");
        }

        if (context.CurrentAssignmentStatus.HasValue &&
            !Enum.IsDefined(
                context.CurrentAssignmentStatus.Value))
        {
            return Invalid("INVALID_ASSIGNMENT_STATE");
        }

        // Completed assistance must have a completed
        // assignment.

        if (context.RequestStatus ==
            HelpRequestStatus.Completed)
        {
            if (!hasAssignment ||
                context.CurrentAssignmentStatus !=
                    AssignmentStatus.Completed)
            {
                return Invalid(
                    "UNSYNCHRONIZED_COMPLETION_STATE");
            }

            return Closed(context, true);
        }

        // Cancellation may occur before or
        // after successful helper assignment.

        if (context.RequestStatus ==
            HelpRequestStatus.Cancelled)
        {
            if (hasAssignment &&
                context.CurrentAssignmentStatus !=
                    AssignmentStatus.Cancelled)
            {
                return Invalid(
                    "UNSYNCHRONIZED_CANCELLATION_STATE");
            }

            return Closed(context, hasAssignment);
        }

        // Matching exhaustion and expiry must not
        // retain an accepted assignment.

        if (context.RequestStatus is
            HelpRequestStatus.Unfulfilled or
            HelpRequestStatus.Expired)
        {
            if (hasAssignment)
            {
                return Invalid(
                    "UNEXPECTED_ASSIGNMENT_FOR_TERMINAL_REQUEST");
            }

            return Closed(context, false);
        }

        // Before assignment.

        if (context.RequestStatus is
            HelpRequestStatus.Searching or
            HelpRequestStatus.WaitingAcceptance)
        {
            if (hasAssignment)
            {
                return Invalid(
                    "UNEXPECTED_PREASSIGNMENT_RELATIONSHIP");
            }

            return new HelpClosureDecision
            {
                IsValidState = true,

                MustStopLocationSharing =
                    !context.HasLocationOwnerConsent,

                MustSuppressNewOffers =
                    !context.HelpingModeEnabled,

                MustPreserveActiveAssignment = false
            };
        }

        // Active assistance requires a synchronized
        // request and assignment relationship.

        if (!hasAssignment)
        {
            return Invalid(
                "ACTIVE_ASSIGNMENT_REQUIRED");
        }

        var synchronized =
            (context.RequestStatus,
             context.CurrentAssignmentStatus) switch
            {
                (HelpRequestStatus.Accepted,
                 AssignmentStatus.Assigned) => true,

                (HelpRequestStatus.OnTheWay,
                 AssignmentStatus.OnTheWay) => true,

                (HelpRequestStatus.Arrived,
                 AssignmentStatus.Arrived) => true,

                _ => false
            };

        if (!synchronized)
        {
            return Invalid(
                "UNSYNCHRONIZED_ASSISTANCE_STATE");
        }

        return new HelpClosureDecision
        {
            IsValidState = true,

            MustStopLocationSharing =
                !context.HasLocationOwnerConsent,

            MustReleaseHelperAllocation = false,

            MustPreserveActiveAssignment = true,

            MustSuppressNewOffers =
                !context.HelpingModeEnabled
        };
    }

    private static HelpClosureDecision Closed(
        HelpClosureContext context,
        bool releaseAllocation)
    {
        return new HelpClosureDecision
        {
            IsValidState = true,

            MustStopLocationSharing = true,

            MustReleaseHelperAllocation =
                releaseAllocation,

            MustWithdrawPendingOffers = true,

            MustPreserveActiveAssignment = false,

            MustSuppressNewOffers =
                !context.HelpingModeEnabled
        };
    }

    private static HelpClosureDecision Invalid(
        string failureCode)
    {
        return new HelpClosureDecision
        {
            IsValidState = false,

            FailureCode = failureCode
        };
    }
}
