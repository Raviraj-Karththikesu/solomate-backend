using Solo_Mate_backend.Services.HelpMe.Authorization;
using Solo_Mate_backend.Services.HelpMe.Cancellation;
using Solo_Mate_backend.Services.HelpMe.Contracts;
using Solo_Mate_backend.Services.HelpMe.Idempotency;

namespace Solo_Mate_backend.Services.HelpMe.Transactions;

/// <summary>
/// Aligns validated cancellation operations with trusted
/// resource snapshots and transaction planning.
///
/// No database mutation, committed-result lookup or runtime
/// authorization infrastructure is implemented here.
/// </summary>
public static class HelpCancellationOperationPolicy
{
    public static HelpTransactionResult
        <HelpCancellationTransactionPlan> CreatePlan(
            HelpCancellationContext context,
            HelpCancellationOperationContext operation,
            IEnumerable<HelpOfferSnapshot> pendingOffers,
            DateTimeOffset occurredAt)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(pendingOffers);

        if (!HelpAuthorizationPolicy
                .ValidateActor(context.Actor).IsAuthorized)
        {
            return Reject("CANCELLATION_NOT_AUTHORIZED");
        }

        if (operation.ActorUserId != context.Actor.UserId)
        {
            return Reject("OPERATION_ACTOR_MISMATCH");
        }

        if (operation.Action != context.Action)
        {
            return Reject("OPERATION_ACTION_MISMATCH");
        }

        var operationMatches = context.Action switch
        {
            HelpCancellationAction.RequesterCancellation =>
                operation.OperationName ==
                    HelpCancellationOperationContextFactory
                        .RequestCancellationOperation &&
                operation.ResourceId ==
                    context.Request.RequestId,

            HelpCancellationAction.HelperWithdrawal =>
                context.Assignment is not null &&
                operation.OperationName ==
                    HelpCancellationOperationContextFactory
                        .AssignmentWithdrawalOperation &&
                operation.ResourceId ==
                    context.Assignment.AssignmentId,

            _ => false
        };

        if (!operationMatches)
        {
            return Reject("OPERATION_RESOURCE_MISMATCH");
        }

        return HelpCancellationTransactionPolicy.CreatePlan(
            context,
            operation.ExpectedVersion,
            pendingOffers,
            occurredAt,
            operation.Reason);
    }

    /// <summary>
    /// Evaluates an existing idempotency record using the
    /// validated operation identity.
    ///
    /// The caller must obtain current result-access
    /// authorization from trusted backend resource checks.
    ///
    /// A replay decision does not execute a mutation.
    /// A NewOperation decision does not authorize execution.
    /// </summary>
    public static HelpIdempotencyReplayDecision EvaluateReplay(
        HelpActorContext actor,
        HelpCancellationOperationContext operation,
        HelpIdempotencyRecord? existingRecord,
        bool canAccessCommittedResult,
        int maximumIdempotencyKeyLength)
    {
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(operation);

        if (!HelpAuthorizationPolicy
                .ValidateActor(actor).IsAuthorized ||
            actor.UserId != operation.ActorUserId)
        {
            return HelpIdempotencyReplayDecision.Denied;
        }

        if (existingRecord is not null &&
            !canAccessCommittedResult)
        {
            return HelpIdempotencyReplayDecision.Denied;
        }

        var replayContext = new HelpIdempotencyReplayContext
        {
            Actor = actor,

            OperationName =
                operation.OperationName,

            IdempotencyKey =
                operation.IdempotencyKey,

            PayloadFingerprint =
                operation.PayloadFingerprint,

            CanAccessCommittedResult =
                canAccessCommittedResult,

            MaximumKeyLength =
                maximumIdempotencyKeyLength
        };

        return HelpIdempotencyReplayPolicy.Evaluate(
            replayContext,
            existingRecord);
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
