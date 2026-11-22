using Solo_Mate_backend.Services.HelpMe.Lifecycle;

namespace Solo_Mate_backend.Services.HelpMe.Location;

public sealed record LocationAccessContext
{
    public required Guid ActorUserId { get; init; }

    public required Guid RequesterUserId { get; init; }

    public required Guid LocationOwnerUserId { get; init; }

    public required Guid? AssignedHelperUserId { get; init; }

    public required HelpRequestStatus RequestStatus
    {
        get;
        init;
    }

    public required bool IsAuthenticated { get; init; }

    public required bool IsTraveler { get; init; }

    public required bool IsAccountActive { get; init; }

    public required bool IsRestricted { get; init; }

    public required bool HasBlockRelationship { get; init; }

    public required bool HasAuthorizedDiscoveryAccess
    {
        get;
        init;
    }

    public required bool HasLocationOwnerConsent
    {
        get;
        init;
    }

    public required bool HasPreciseSharingConsent
    {
        get;
        init;
    }

    public required bool IsLocationFresh { get; init; }

    public required bool IsSharingActive { get; init; }
}
