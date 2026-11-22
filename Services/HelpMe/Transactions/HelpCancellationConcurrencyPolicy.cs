using Solo_Mate_backend.Services.HelpMe.Cancellation;
using Solo_Mate_backend.Services.HelpMe.Contracts;
using Solo_Mate_backend.Services.HelpMe.Validation;

namespace Solo_Mate_backend.Services.HelpMe.Transactions;

/// <summary>
/// Validates cancellation transaction plans against
/// current trusted request and assignment snapshots.
///
/// This policy does not replace resource authorization,
/// EF Core optimistic concurrency or database transaction
/// enforcement.
///
/// The persistence adapter must independently enforce
/// original RowVersion values during database writes.
/// </summary>
public static class HelpCancellationConcurrencyPolicy
{
    public static bool MatchesCurrentResources(
        HelpCancellationTransactionPlan plan,
        HelpRequestSnapshot currentRequest,
        HelpAssignmentSnapshot? currentAssignment)
    {
        ArgumentNullException.ThrowIfNull(plan);

        ArgumentNullException.ThrowIfNull(currentRequest);

        if (plan.RequestId == Guid.Empty ||
            currentRequest.RequestId == Guid.Empty ||
            plan.ActorUserId == Guid.Empty ||
            currentRequest.RequesterUserId == Guid.Empty)
        {
            return false;
        }

        if (!Enum.IsDefined(plan.Action))
        {
            return false;
        }

        if (plan.RequestId != currentRequest.RequestId)
        {
            return false;
        }

        if (plan.PreviousRequestStatus != currentRequest.Status)
        {
            return false;
        }

        if (!ConcurrencyVersionValidator.Matches(
                plan.RequestExpectedVersion,
                currentRequest.Version))
        {
            return false;
        }

        // Requester cancellation may only originate
        // from the owner of the related request.

        if (plan.Action ==
                HelpCancellationAction.RequesterCancellation &&
            plan.ActorUserId != currentRequest.RequesterUserId)
        {
            return false;
        }

        // A pre-assignment cancellation must not be
        // executed if an assignment has appeared
        // since the transaction plan was created.

        if (plan.AssignmentId is null)
        {
            return
                plan.Action ==
                    HelpCancellationAction.RequesterCancellation &&
                currentAssignment is null &&
                plan.HelperUserId is null &&
                plan.AssignmentExpectedVersion is null &&
                plan.PreviousAssignmentStatus is null &&
                plan.NewAssignmentStatus is null;
        }

        // Active cancellation and withdrawal require
        // the same current assignment relationship.

        if (currentAssignment is null ||
            plan.AssignmentId == Guid.Empty ||
            currentAssignment.AssignmentId == Guid.Empty ||
            currentAssignment.OfferId == Guid.Empty ||
            currentAssignment.HelperUserId == Guid.Empty)
        {
            return false;
        }

        if (plan.AssignmentId !=
                currentAssignment.AssignmentId ||
            currentAssignment.RequestId !=
                currentRequest.RequestId ||
            plan.HelperUserId !=
                currentAssignment.HelperUserId ||
            currentAssignment.HelperUserId ==
                currentRequest.RequesterUserId)
        {
            return false;
        }

        if (plan.PreviousAssignmentStatus !=
                currentAssignment.Status)
        {
            return false;
        }

        if (plan.Action ==
                HelpCancellationAction.HelperWithdrawal &&
            plan.ActorUserId !=
                currentAssignment.HelperUserId)
        {
            return false;
        }

        return ConcurrencyVersionValidator.Matches(
            plan.AssignmentExpectedVersion,
            currentAssignment.Version);
    }
}
