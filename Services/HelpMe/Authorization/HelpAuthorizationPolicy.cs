using Solo_Mate_backend.Services.HelpMe.Contracts;
using Solo_Mate_backend.Services.HelpMe.Lifecycle;

namespace Solo_Mate_backend.Services.HelpMe.Authorization;

public static class HelpAuthorizationPolicy
{
    public static HelpAuthorizationResult ValidateActor(
        HelpActorContext actor)
    {
        ArgumentNullException.ThrowIfNull(actor);

        if (!actor.IsAuthenticated)
        {
            return Deny(
                HelpAuthorizationFailure.AuthenticationRequired);
        }

        if (actor.UserId == Guid.Empty)
        {
            return Deny(
                HelpAuthorizationFailure.InvalidIdentity);
        }

        if (!actor.IsTraveler)
        {
            return Deny(
                HelpAuthorizationFailure.TravelerRoleRequired);
        }

        if (!actor.IsAccountActive)
        {
            return Deny(
                HelpAuthorizationFailure.InactiveAccount);
        }

        if (actor.IsRestricted)
        {
            return Deny(
                HelpAuthorizationFailure.AccountRestricted);
        }

        return Allow();
    }

    public static HelpAuthorizationResult CanDiscover(
        HelpActorContext actor,
        HelpRequestSnapshot request,
        DateTimeOffset now)
    {
        var ownership = ValidateRequester(
            actor,
            request);

        if (!ownership.IsAuthorized)
        {
            return ownership;
        }

        if (request.ExpiresAt.HasValue &&
            now >= request.ExpiresAt.Value)
        {
            return Deny(
                HelpAuthorizationFailure.OfferExpired);
        }

        return request.Status is
            HelpRequestStatus.Searching or
            HelpRequestStatus.WaitingAcceptance
            ? Allow()
            : Deny(
                HelpAuthorizationFailure.InvalidResourceState);
    }

    public static HelpAuthorizationResult CanCancel(
        HelpActorContext actor,
        HelpRequestSnapshot request)
    {
        var ownership = ValidateRequester(
            actor,
            request);

        if (!ownership.IsAuthorized)
        {
            return ownership;
        }

        if (HelpRequestLifecyclePolicy
            .RequiresCancellationApproval(request.Status))
        {
            return Deny(
                HelpAuthorizationFailure
                    .ActiveCancellationApprovalRequired);
        }

        return HelpRequestLifecyclePolicy.CanTransition(
            request.Status,
            HelpRequestStatus.Cancelled)
            ? Allow()
            : Deny(
                HelpAuthorizationFailure.InvalidResourceState);
    }

    public static HelpAuthorizationResult CanRespondToOffer(
        HelpActorContext actor,
        HelpRequestSnapshot request,
        HelpOfferSnapshot offer,
        bool accept,
        bool helperEligible,
        bool hasBlockRelationship,
        bool assignmentExists,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(request);

        ArgumentNullException.ThrowIfNull(offer);

        var actorResult = ValidateActor(actor);

        if (!actorResult.IsAuthorized)
        {
            return actorResult;
        }

        if (offer.OfferId == Guid.Empty ||
            request.RequestId == Guid.Empty ||
            request.RequesterUserId == Guid.Empty ||
            offer.RequestId != request.RequestId ||
            offer.HelperUserId == request.RequesterUserId)
        {
            return Deny(
                HelpAuthorizationFailure
                    .InvalidResourceRelationship);
        }

        if (offer.HelperUserId != actor.UserId)
        {
            return Deny(
                HelpAuthorizationFailure
                    .OfferRecipientRequired);
        }

        if (request.Status !=
                HelpRequestStatus.WaitingAcceptance ||
            offer.Status != HelpOfferStatus.Pending)
        {
            return Deny(
                HelpAuthorizationFailure.InvalidResourceState);
        }

        if (now >= offer.ExpiresAt ||
            (request.ExpiresAt.HasValue &&
             now >= request.ExpiresAt.Value))
        {
            return Deny(
                HelpAuthorizationFailure.OfferExpired);
        }

        // Declining does not require matching eligibility.

        if (!accept)
        {
            return Allow();
        }

        if (assignmentExists)
        {
            return Deny(
                HelpAuthorizationFailure.ExistingAssignment);
        }

        if (hasBlockRelationship)
        {
            return Deny(
                HelpAuthorizationFailure
                    .BlockRelationshipExists);
        }

        if (!helperEligible)
        {
            return Deny(
                HelpAuthorizationFailure.HelperNotEligible);
        }

        return Allow();
    }

    public static HelpAuthorizationResult CanUpdateProgress(
        HelpActorContext actor,
        HelpRequestSnapshot request,
        HelpAssignmentSnapshot assignment,
        AssignmentStatus nextStatus)
    {
        var relationship = ValidateAssignment(
            request,
            assignment);

        if (!relationship.IsAuthorized)
        {
            return relationship;
        }

        var actorResult = ValidateActor(actor);

        if (!actorResult.IsAuthorized)
        {
            return actorResult;
        }

        if (assignment.HelperUserId != actor.UserId)
        {
            return Deny(
                HelpAuthorizationFailure
                    .AssignedHelperRequired);
        }

        var synchronizedTransition =
            request.Status == HelpRequestStatus.Accepted &&
            assignment.Status == AssignmentStatus.Assigned &&
            nextStatus == AssignmentStatus.OnTheWay ||

            request.Status == HelpRequestStatus.OnTheWay &&
            assignment.Status == AssignmentStatus.OnTheWay &&
            nextStatus == AssignmentStatus.Arrived;

        if (!synchronizedTransition ||
            !AssignmentLifecyclePolicy.CanTransition(
                assignment.Status,
                nextStatus))
        {
            return Deny(
                HelpAuthorizationFailure.InvalidResourceState);
        }

        return Allow();
    }

    public static HelpAuthorizationResult CanComplete(
        HelpActorContext actor,
        HelpRequestSnapshot request,
        HelpAssignmentSnapshot assignment)
    {
        var ownership = ValidateRequester(
            actor,
            request);

        if (!ownership.IsAuthorized)
        {
            return ownership;
        }

        var relationship = ValidateAssignment(
            request,
            assignment);

        if (!relationship.IsAuthorized)
        {
            return relationship;
        }

        if (request.Status != HelpRequestStatus.Arrived ||
            assignment.Status != AssignmentStatus.Arrived)
        {
            return Deny(
                HelpAuthorizationFailure.InvalidResourceState);
        }

        return Allow();
    }

    public static HelpAuthorizationResult CanSubmitFeedback(
        HelpActorContext actor,
        HelpRequestSnapshot request,
        HelpAssignmentSnapshot assignment,
        bool feedbackExists)
    {
        var ownership = ValidateRequester(
            actor,
            request);

        if (!ownership.IsAuthorized)
        {
            return ownership;
        }

        var relationship = ValidateAssignment(
            request,
            assignment);

        if (!relationship.IsAuthorized)
        {
            return relationship;
        }

        if (request.Status != HelpRequestStatus.Completed ||
            assignment.Status != AssignmentStatus.Completed)
        {
            return Deny(
                HelpAuthorizationFailure.InvalidResourceState);
        }

        if (feedbackExists)
        {
            return Deny(
                HelpAuthorizationFailure.FeedbackAlreadyExists);
        }

        return Allow();
    }

    public static HelpAuthorizationResult CanUpdateOwnSettings(
        HelpActorContext actor,
        Guid targetUserId)
    {
        var actorResult = ValidateActor(actor);

        if (!actorResult.IsAuthorized)
        {
            return actorResult;
        }

        return targetUserId != Guid.Empty &&
               targetUserId == actor.UserId
            ? Allow()
            : Deny(
                HelpAuthorizationFailure.OwnershipRequired);
    }

    private static HelpAuthorizationResult ValidateRequester(
        HelpActorContext actor,
        HelpRequestSnapshot request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var actorResult = ValidateActor(actor);

        if (!actorResult.IsAuthorized)
        {
            return actorResult;
        }

        if (request.RequestId == Guid.Empty ||
            request.RequesterUserId == Guid.Empty)
        {
            return Deny(
                HelpAuthorizationFailure.InvalidIdentity);
        }

        return request.RequesterUserId == actor.UserId
            ? Allow()
            : Deny(
                HelpAuthorizationFailure.OwnershipRequired);
    }

    private static HelpAuthorizationResult ValidateAssignment(
        HelpRequestSnapshot request,
        HelpAssignmentSnapshot assignment)
    {
        ArgumentNullException.ThrowIfNull(request);

        ArgumentNullException.ThrowIfNull(assignment);

        if (request.RequestId == Guid.Empty ||
            request.RequesterUserId == Guid.Empty ||
            assignment.AssignmentId == Guid.Empty ||
            assignment.OfferId == Guid.Empty ||
            assignment.HelperUserId == Guid.Empty ||
            assignment.RequestId != request.RequestId ||
            assignment.HelperUserId == request.RequesterUserId)
        {
            return Deny(
                HelpAuthorizationFailure
                    .InvalidResourceRelationship);
        }

        return Allow();
    }

    private static HelpAuthorizationResult Allow()
    {
        return new HelpAuthorizationResult(
            HelpAuthorizationFailure.None);
    }

    private static HelpAuthorizationResult Deny(
        HelpAuthorizationFailure failure)
    {
        return new HelpAuthorizationResult(failure);
    }
}
