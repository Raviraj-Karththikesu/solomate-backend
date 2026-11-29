using Solo_Mate_backend.DTOs.HelpMe.Responses;
using Solo_Mate_backend.Interfaces.Repositories.HelpMe;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Services.HelpMe.Authorization;
using Solo_Mate_backend.Services.HelpMe.Contracts;
using Solo_Mate_backend.Services.HelpMe.Location;
using L = Solo_Mate_backend.Services.HelpMe.Lifecycle;

namespace Solo_Mate_backend.Services.HelpMe.Application;

internal static class HelpMeResponseMapper
{
    public static AssignmentResponseDto ToDto(HelpAssignmentView view) => new()
    {
        AssignmentId = view.Assignment.Id, RequestId = view.Assignment.HelpRequestId,
        HelperUserId = view.Assignment.HelperUserId, HelperDisplayName = view.HelperDisplayName,
        Status = (L.AssignmentStatus)view.Assignment.Status, AssignedAt = view.Assignment.AssignedAt,
        ArrivedAt = view.Assignment.ArrivedAt, CompletedAt = view.Assignment.CompletedAt,
        Version = HelpMeVersion.FromRowVersion(view.Assignment.RowVersion)
    };

    public static HelpRequestResponseDto ToDto(HelpRequest request, HelpAssignmentView? assignment,
        HelpActorContext actor, DateTimeOffset now, HelpMeModuleOptions options) => new()
    {
        RequestId = request.Id, CategoryCode = request.CategoryCode, Urgency = request.UrgencyCode,
        Details = request.Details, Status = (L.HelpRequestStatus)request.Status, CreatedAt = request.CreatedAt,
        UpdatedAt = request.UpdatedAt, ExpiresAt = request.ExpiresAt,
        Location = Location(request, assignment?.Assignment.HelperUserId, actor, discoveryAccess: true, now, options),
        Assignment = assignment is null ? null : ToDto(assignment),
        Version = HelpMeVersion.FromRowVersion(request.RowVersion)
    };

    public static HelpOfferResponseDto ToDto(HelpOfferView view, HelpActorContext actor, DateTimeOffset now,
        HelpMeModuleOptions options)
    {
        var offer = view.Offer;
        var pending = offer.Status == Enums.HelpOfferStatus.Pending && offer.ExpiresAt > now;
        // Pre-acceptance offers show at most the requester's coarse label (HM-B05); never coordinates.
        var location = Location(view.Request, null, actor, discoveryAccess: pending, now, options);
        return new HelpOfferResponseDto
        {
            OfferId = offer.Id, RequestId = offer.HelpRequestId, CategoryCode = view.Request.CategoryCode,
            Urgency = view.Request.UrgencyCode,
            ApproximateLocationLabel = location.AccessLevel == LocationAccessLevel.None ? null : location.LocationLabel,
            Status = (L.HelpOfferStatus)offer.Status, SentAt = offer.CreatedAt, ExpiresAt = offer.ExpiresAt,
            RespondedAt = offer.RespondedAt, Version = HelpMeVersion.FromRowVersion(offer.RowVersion)
        };
    }

    private static HelpLocationResponseDto Location(HelpRequest request, Guid? assignedHelper, HelpActorContext actor,
        bool discoveryAccess, DateTimeOffset now, HelpMeModuleOptions options)
    {
        var fresh = request.LocationCapturedAt is DateTimeOffset captured &&
                    captured <= now && now - captured <= options.Matching.LocationFreshness;
        var level = LocationPrivacyPolicy.Evaluate(new LocationAccessContext
        {
            ActorUserId = actor.UserId, RequesterUserId = request.RequesterUserId,
            LocationOwnerUserId = request.RequesterUserId, AssignedHelperUserId = assignedHelper,
            RequestStatus = (L.HelpRequestStatus)request.Status, IsAuthenticated = actor.IsAuthenticated,
            IsTraveler = actor.IsTraveler, IsAccountActive = actor.IsAccountActive, IsRestricted = actor.IsRestricted,
            HasBlockRelationship = false, HasAuthorizedDiscoveryAccess = discoveryAccess,
            HasLocationOwnerConsent = request.LocationSharingConsent,
            HasPreciseSharingConsent = request.LocationSharingConsent,
            // A label-only location is still a coarse, consented location.
            IsLocationFresh = fresh || (request.LocationCapturedAt is null && request.LocationLabel is not null),
            IsSharingActive = request.IsLocationSharingActive || (request.LocationSharingConsent && request.LocationLabel is not null)
        });
        // The approved response contract exposes no precise-coordinate factory: even Precise
        // access is returned as the coarse label. Live coordinates need a separately approved channel.
        return level == LocationAccessLevel.None
            ? HelpLocationResponseDto.Hidden()
            : HelpLocationResponseDto.Approximate(request.LocationLabel);
    }
}
