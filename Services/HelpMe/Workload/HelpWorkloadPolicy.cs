using Solo_Mate_backend.Services.HelpMe.Authorization;
using Solo_Mate_backend.Services.HelpMe.Lifecycle;

namespace Solo_Mate_backend.Services.HelpMe.Workload;

public static class HelpWorkloadPolicy
{
    // Project-lead-approved workload restrictions.

    public const int MaximumActiveRequestsPerRequester = 1;

    public const int MaximumActiveAssignmentsPerHelper = 1;

    public static bool IsActiveRequestStatus(
        HelpRequestStatus status)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(
                nameof(status));
        }

        return status is
            HelpRequestStatus.Searching or
            HelpRequestStatus.WaitingAcceptance or
            HelpRequestStatus.Accepted or
            HelpRequestStatus.OnTheWay or
            HelpRequestStatus.Arrived;
    }

    public static bool IsActiveAssignmentStatus(
        AssignmentStatus status)
    {
        if (!Enum.IsDefined(status))
        {
            throw new ArgumentOutOfRangeException(
                nameof(status));
        }

        return status is
            AssignmentStatus.Assigned or
            AssignmentStatus.OnTheWay or
            AssignmentStatus.Arrived;
    }

    public static HelpWorkloadDecision CanCreateRequest(
        HelpWorkloadContext context)
    {
        var validation = ValidateContext(context);

        if (!validation.IsAllowed)
        {
            return validation;
        }

        if (context.ActiveRequestCount >=
            MaximumActiveRequestsPerRequester)
        {
            return Deny(
                HelpWorkloadFailure
                    .ActiveRequestLimitReached);
        }

        return Allow();
    }

    public static HelpWorkloadDecision CanAcceptAssignment(
        HelpWorkloadContext context)
    {
        var validation = ValidateContext(context);

        if (!validation.IsAllowed)
        {
            return validation;
        }

        if (context.ActiveAssignmentCount >=
            MaximumActiveAssignmentsPerHelper)
        {
            return Deny(
                HelpWorkloadFailure
                    .ActiveAssignmentLimitReached);
        }

        return Allow();
    }

    /// <summary>
    /// A preliminary eligibility check for a candidate.
    /// Acceptance must recheck the workload transactionally.
    /// </summary>
    public static bool HasAvailableHelperCapacity(
        int activeAssignmentCount)
    {
        return activeAssignmentCount >= 0 &&
               activeAssignmentCount <
                   MaximumActiveAssignmentsPerHelper;
    }

    private static HelpWorkloadDecision ValidateContext(
        HelpWorkloadContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        ArgumentNullException.ThrowIfNull(context.Actor);

        if (context.Actor.UserId == Guid.Empty ||
            context.WorkloadOwnerUserId == Guid.Empty)
        {
            return Deny(
                HelpWorkloadFailure.InvalidIdentity);
        }

        if (!HelpAuthorizationPolicy
                .ValidateActor(context.Actor)
                .IsAuthorized ||
            context.Actor.UserId !=
                context.WorkloadOwnerUserId)
        {
            return Deny(
                HelpWorkloadFailure.UnauthorizedActor);
        }

        if (context.ActiveRequestCount < 0 ||
            context.ActiveAssignmentCount < 0)
        {
            return Deny(
                HelpWorkloadFailure.InvalidWorkloadState);
        }

        return Allow();
    }

    private static HelpWorkloadDecision Allow()
    {
        return new HelpWorkloadDecision(
            HelpWorkloadFailure.None);
    }

    private static HelpWorkloadDecision Deny(
        HelpWorkloadFailure failure)
    {
        return new HelpWorkloadDecision(failure);
    }
}
