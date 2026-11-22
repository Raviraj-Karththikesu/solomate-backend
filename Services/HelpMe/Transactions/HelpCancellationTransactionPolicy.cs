using Solo_Mate_backend.Services.HelpMe.Cancellation;
using Solo_Mate_backend.Services.HelpMe.Closure;
using Solo_Mate_backend.Services.HelpMe.Contracts;
using Solo_Mate_backend.Services.HelpMe.Lifecycle;
using Solo_Mate_backend.Services.HelpMe.Notifications;
using Solo_Mate_backend.Services.HelpMe.Validation;

namespace Solo_Mate_backend.Services.HelpMe.Transactions;

public static class HelpCancellationTransactionPolicy
{
    public static HelpTransactionResult<HelpCancellationTransactionPlan>
        CreatePlan(
            HelpCancellationContext context,
            string expectedVersion,
            IEnumerable<HelpOfferSnapshot> pendingOffers,
            DateTimeOffset occurredAt,
            string? reason = null)
    {
        ArgumentNullException.ThrowIfNull(context);

        ArgumentNullException.ThrowIfNull(pendingOffers);

        var decision =
            HelpCancellationPolicy.Evaluate(context);

        if (!decision.IsAllowed ||
            !HelpCancellationTransitionPolicy.CanCancel(context))
        {
            return Reject("CANCELLATION_NOT_AUTHORIZED");
        }

        if (!HelpApprovedValidationLimits
                .IsCancellationReasonValid(reason))
        {
            return Reject("INVALID_CANCELLATION_REASON");
        }

        if (occurredAt == default)
        {
            return Reject("INVALID_OPERATION_TIMESTAMP");
        }

        var request = context.Request;

        var assignment = context.Assignment;

        if (!ConcurrencyVersionValidator.IsValid(
                request.Version))
        {
            return Reject("INVALID_REQUEST_VERSION");
        }

        if (assignment is not null &&
            !ConcurrencyVersionValidator.IsValid(
                assignment.Version))
        {
            return Reject("INVALID_ASSIGNMENT_VERSION");
        }

        // Request cancellation uses the request version.
        // Helper withdrawal uses the assignment version.

        var currentVersion =
            context.Action ==
                HelpCancellationAction.HelperWithdrawal
                ? assignment!.Version
                : request.Version;

        if (!ConcurrencyVersionValidator.Matches(
                expectedVersion,
                currentVersion))
        {
            return Reject("CONCURRENCY_CONFLICT");
        }

        var closure =
            HelpClosurePolicy.Evaluate(
                new HelpClosureContext
                {
                    RequestId = request.RequestId,

                    RequestStatus =
                        HelpRequestStatus.Cancelled,

                    AssignmentId =
                        assignment?.AssignmentId,

                    CurrentAssignmentStatus =
                        assignment is null
                            ? null
                            : AssignmentStatus.Cancelled,

                    // A cancelled assistance relationship
                    // must always stop location sharing.
                    // These inputs do not change that
                    // terminal-state decision.

                    IsLocationSharingActive = true,

                    HasLocationOwnerConsent = false,

                    HelpingModeEnabled = true
                });

        if (!closure.IsValidState)
        {
            return Reject("INVALID_CLOSURE_STATE");
        }

        IReadOnlyList<HelpNotificationEvent> events;

        try
        {
            events =
                HelpCancellationNotificationPolicy.CreateEvents(
                    context,
                    pendingOffers,
                    occurredAt);
        }
        catch (InvalidOperationException)
        {
            return Reject("INVALID_PENDING_OFFER_STATE");
        }

        if (events.Any(notification =>
                !HelpNotificationEventValidator.IsValid(
                    notification)))
        {
            return Reject("INVALID_NOTIFICATION_EVENT");
        }

        var plan = new HelpCancellationTransactionPlan
        {
            RequestId = request.RequestId,

            AssignmentId = assignment?.AssignmentId,

            HelperUserId = assignment?.HelperUserId,

            ActorUserId = context.Actor.UserId,

            Action = context.Action,

            Reason = reason,

            PreviousRequestStatus = request.Status,

            NewRequestStatus =
                HelpRequestStatus.Cancelled,

            PreviousAssignmentStatus =
                assignment?.Status,

            NewAssignmentStatus =
                decision.NewAssignmentStatus,

            RequestExpectedVersion = request.Version,

            AssignmentExpectedVersion =
                assignment?.Version,

            WithdrawPendingOffers =
                decision.MustWithdrawPendingOffers,

            StopLocationSharing =
                closure.MustStopLocationSharing,

            ReleaseHelperAllocation =
                closure.MustReleaseHelperAllocation,

            AppendStatusHistory =
                decision.MustRecordHistory,

            PersistIdempotencyResult =
                decision.MustPersistIdempotencyResult,

            OutboxEvents = events,

            OccurredAt =
                occurredAt.ToUniversalTime()
        };

        // This result indicates that the plan is valid.
        // It does not indicate that a database transaction
        // has already been committed.

        return HelpTransactionResult
            <HelpCancellationTransactionPlan>
            .Commit(plan);
    }

    private static HelpTransactionResult
        <HelpCancellationTransactionPlan> Reject(
            string failureCode)
    {
        return HelpTransactionResult
            <HelpCancellationTransactionPlan>
            .Rollback(failureCode);
    }
}
