using Solo_Mate_backend.Services.HelpMe.Lifecycle;

namespace Solo_Mate_backend.Services.HelpMe.Location;

public static class LocationPrivacyPolicy
{
    public static LocationAccessLevel Evaluate(
        LocationAccessContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (!context.IsAuthenticated ||
            !context.IsTraveler ||
            !context.IsAccountActive ||
            context.IsRestricted ||
            context.HasBlockRelationship ||
            context.ActorUserId == Guid.Empty ||
            context.RequesterUserId == Guid.Empty ||
            context.LocationOwnerUserId == Guid.Empty)
        {
            return LocationAccessLevel.None;
        }

        if (!Enum.IsDefined(context.RequestStatus) ||
            HelpRequestLifecyclePolicy.IsTerminal(
                context.RequestStatus))
        {
            return LocationAccessLevel.None;
        }

        if (!context.HasLocationOwnerConsent ||
            !context.IsLocationFresh ||
            !context.IsSharingActive)
        {
            return LocationAccessLevel.None;
        }

        if (context.AssignedHelperUserId.HasValue &&
            (context.AssignedHelperUserId.Value == Guid.Empty ||
             context.AssignedHelperUserId.Value ==
                 context.RequesterUserId))
        {
            return LocationAccessLevel.None;
        }

        var hasAssignment =
            context.AssignedHelperUserId.HasValue;

        var isRequester =
            context.ActorUserId ==
            context.RequesterUserId;

        var isAssignedHelper =
            context.AssignedHelperUserId.HasValue &&
            context.ActorUserId ==
                context.AssignedHelperUserId.Value;

        var ownerIsRequester =
            context.LocationOwnerUserId ==
            context.RequesterUserId;

        var ownerIsAssignedHelper =
            context.AssignedHelperUserId.HasValue &&
            context.LocationOwnerUserId ==
                context.AssignedHelperUserId.Value;

        if (context.RequestStatus is
            HelpRequestStatus.Searching or
            HelpRequestStatus.WaitingAcceptance)
        {
            if (hasAssignment)
            {
                return LocationAccessLevel.None;
            }

            // Only the requester's location may be projected
            // through this pre-assignment access policy.
            // Discovery of helper locations requires a
            // separate verified candidate relationship.

            if (!ownerIsRequester)
            {
                return LocationAccessLevel.None;
            }

            return context.HasAuthorizedDiscoveryAccess
                ? LocationAccessLevel.Approximate
                : LocationAccessLevel.None;
        }

        if (context.RequestStatus is
            HelpRequestStatus.Accepted or
            HelpRequestStatus.OnTheWay or
            HelpRequestStatus.Arrived)
        {
            if (!hasAssignment)
            {
                return LocationAccessLevel.None;
            }

            if (!isRequester && !isAssignedHelper)
            {
                return LocationAccessLevel.None;
            }

            if (!ownerIsRequester &&
                !ownerIsAssignedHelper)
            {
                return LocationAccessLevel.None;
            }

            return context.HasPreciseSharingConsent
                ? LocationAccessLevel.Precise
                : LocationAccessLevel.Approximate;
        }

        return LocationAccessLevel.None;
    }
}
