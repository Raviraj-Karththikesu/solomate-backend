using Solo_Mate_backend.Services.HelpMe.Contracts;

namespace Solo_Mate_backend.Services.HelpMe.Authorization;

public static class HelpReadAccessPolicy
{
    public static bool CanReadRequest(
        HelpActorContext actor,
        HelpRequestSnapshot request)
    {
        ArgumentNullException.ThrowIfNull(request);

        return HelpAuthorizationPolicy
                   .ValidateActor(actor).IsAuthorized &&
               request.RequestId != Guid.Empty &&
               request.RequesterUserId != Guid.Empty &&
               actor.UserId == request.RequesterUserId;
    }

    public static bool CanReadOffer(
        HelpActorContext actor,
        HelpRequestSnapshot request,
        HelpOfferSnapshot offer,
        bool hasBlockRelationship)
    {
        ArgumentNullException.ThrowIfNull(request);

        ArgumentNullException.ThrowIfNull(offer);

        return HelpAuthorizationPolicy
                   .ValidateActor(actor).IsAuthorized &&
               !hasBlockRelationship &&
               request.RequestId != Guid.Empty &&
               request.RequesterUserId != Guid.Empty &&
               offer.OfferId != Guid.Empty &&
               offer.HelperUserId != Guid.Empty &&
               offer.RequestId == request.RequestId &&
               offer.HelperUserId !=
                   request.RequesterUserId &&
               actor.UserId == offer.HelperUserId;
    }

    public static bool CanReadAssignment(
        HelpActorContext actor,
        HelpRequestSnapshot request,
        HelpAssignmentSnapshot assignment,
        bool hasBlockRelationship)
    {
        ArgumentNullException.ThrowIfNull(request);

        ArgumentNullException.ThrowIfNull(assignment);

        if (!HelpAuthorizationPolicy
                .ValidateActor(actor).IsAuthorized ||
            hasBlockRelationship)
        {
            return false;
        }

        if (request.RequestId == Guid.Empty ||
            request.RequesterUserId == Guid.Empty ||
            assignment.AssignmentId == Guid.Empty ||
            assignment.OfferId == Guid.Empty ||
            assignment.HelperUserId == Guid.Empty ||
            assignment.RequestId != request.RequestId ||
            assignment.HelperUserId ==
                request.RequesterUserId)
        {
            return false;
        }

        return actor.UserId == request.RequesterUserId ||
               actor.UserId == assignment.HelperUserId;
    }

    public static bool CanReadStatusHistory(
        HelpActorContext actor,
        HelpRequestSnapshot request)
    {
        return CanReadRequest(actor, request);
    }

    public static bool CanReadFeedback(
        HelpActorContext actor,
        HelpRequestSnapshot request,
        HelpFeedbackSnapshot feedback)
    {
        ArgumentNullException.ThrowIfNull(feedback);

        return CanReadRequest(actor, request) &&
               feedback.FeedbackId != Guid.Empty &&
               feedback.RequestId == request.RequestId &&
               feedback.RaterUserId ==
                   request.RequesterUserId &&
               feedback.HelperUserId != Guid.Empty &&
               feedback.HelperUserId !=
                   request.RequesterUserId;
    }
}
