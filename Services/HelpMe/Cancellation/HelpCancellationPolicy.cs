using Solo_Mate_backend.Services.HelpMe.Authorization;
using Solo_Mate_backend.Services.HelpMe.Lifecycle;

namespace Solo_Mate_backend.Services.HelpMe.Cancellation;

public static class HelpCancellationPolicy
{
    public static HelpCancellationDecision Evaluate(
        HelpCancellationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        ArgumentNullException.ThrowIfNull(context.Actor);

        ArgumentNullException.ThrowIfNull(context.Request);

        var actor = context.Actor;

        var request = context.Request;

        var assignment = context.Assignment;

        if (!HelpAuthorizationPolicy
                .ValidateActor(actor)
                .IsAuthorized)
        {
            return Deny(
                HelpCancellationFailure.UnauthorizedActor);
        }

        if (!Enum.IsDefined(context.Action))
        {
            return Deny(
                HelpCancellationFailure
                    .InvalidCancellationAction);
        }

        if (request.RequestId == Guid.Empty ||
            request.RequesterUserId == Guid.Empty)
        {
            return Deny(
                HelpCancellationFailure
                    .InvalidResourceRelationship);
        }

        if (context.Action ==
                HelpCancellationAction.RequesterCancellation &&
            actor.UserId != request.RequesterUserId)
        {
            return Deny(
                HelpCancellationFailure.OwnershipRequired);
        }

        if (context.Action ==
                HelpCancellationAction.HelperWithdrawal &&
            (assignment is null ||
             actor.UserId != assignment.HelperUserId))
        {
            return Deny(
                HelpCancellationFailure.AssignedHelperRequired);
        }

        // Terminal and undefined states cannot be reopened.

        if (!Enum.IsDefined(request.Status) ||
            request.Status is
                HelpRequestStatus.Completed or
                HelpRequestStatus.Cancelled or
                HelpRequestStatus.Expired or
                HelpRequestStatus.Unfulfilled)
        {
            return Deny(
                HelpCancellationFailure.InvalidRequestState);
        }

        // Cancellation before assignment.

        if (request.Status is
            HelpRequestStatus.Searching or
            HelpRequestStatus.WaitingAcceptance)
        {
            if (assignment is not null)
            {
                return Deny(
                    HelpCancellationFailure
                        .InvalidResourceRelationship);
            }

            if (context.Action !=
                HelpCancellationAction.RequesterCancellation)
            {
                return Deny(
                    HelpCancellationFailure
                        .AssignedHelperRequired);
            }

            return Allow(hasAssignment: false);
        }

        // Active assignment cancellation or withdrawal.

        if (request.Status is not
            (HelpRequestStatus.Accepted or
             HelpRequestStatus.OnTheWay or
             HelpRequestStatus.Arrived))
        {
            return Deny(
                HelpCancellationFailure.InvalidRequestState);
        }

        if (assignment is null)
        {
            return Deny(
                HelpCancellationFailure
                    .InvalidResourceRelationship);
        }

        if (assignment.AssignmentId == Guid.Empty ||
            assignment.OfferId == Guid.Empty ||
            assignment.HelperUserId == Guid.Empty ||
            assignment.RequestId != request.RequestId ||
            assignment.HelperUserId ==
                request.RequesterUserId)
        {
            return Deny(
                HelpCancellationFailure
                    .InvalidResourceRelationship);
        }

        // Request and assignment states must agree.

        var synchronized =
            (request.Status, assignment.Status) switch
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
            return Deny(
                HelpCancellationFailure.InvalidAssignmentState);
        }

        if (context.Action ==
            HelpCancellationAction.RequesterCancellation)
        {
            if (actor.UserId != request.RequesterUserId)
            {
                return Deny(
                    HelpCancellationFailure.OwnershipRequired);
            }
        }
        else if (context.Action ==
                 HelpCancellationAction.HelperWithdrawal)
        {
            if (actor.UserId != assignment.HelperUserId)
            {
                return Deny(
                    HelpCancellationFailure.AssignedHelperRequired);
            }
        }

        return Allow(hasAssignment: true);
    }

    private static HelpCancellationDecision Allow(
        bool hasAssignment)
    {
        return new HelpCancellationDecision
        {
            Failure = HelpCancellationFailure.None,

            NewRequestStatus =
                HelpRequestStatus.Cancelled,

            NewAssignmentStatus =
                hasAssignment
                    ? AssignmentStatus.Cancelled
                    : null,

            MustWithdrawPendingOffers = true,

            MustStopLocationSharing = true,

            MustReleaseHelperAllocation = hasAssignment,

            MustRecordHistory = true,

            MustGenerateNotificationEvents = true,

            MustPersistIdempotencyResult = true
        };
    }

    private static HelpCancellationDecision Deny(
        HelpCancellationFailure failure)
    {
        return new HelpCancellationDecision
        {
            Failure = failure
        };
    }
}
