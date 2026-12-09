using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Solo_Mate_backend.DTOs.ConnectMe;
using Solo_Mate_backend.Interfaces.Services.ConnectMe;
using Solo_Mate_backend.Services.Authentication;
using Solo_Mate_backend.Services.ConnectMe;

namespace Solo_Mate_backend.Controllers.ConnectMe;

[NonController]
[ApiController]
[ConnectMeApi]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Authorize(Roles = AuthConstants.Roles.Traveler)]
[Route("api/v1/connect-me")]
public sealed class ConnectMeController(
    IConnectMeService service,
    ConnectMeSignalRPublisher publisher,
    Solo_Mate_backend.Interfaces.Repositories.ConnectMe.IDiscoveryPreferenceRepository discoveryPreferences)
    : ControllerBase
{
    private Guid Actor =>
        ConnectMeApiAttribute.GetActor(User);

    // The caller's own discovery opt-in. Others see a traveler only while this is enabled.
    [HttpGet("discovery-preferences")]
    public Task<DiscoveryPreferencesDto> GetDiscoveryPreferences(CancellationToken ct) =>
        discoveryPreferences.GetAsync(Actor, ct);

    [HttpPut("discovery-preferences")]
    public Task<DiscoveryPreferencesDto> UpdateDiscoveryPreferences(
        [FromBody] DiscoveryPreferencesDto request, CancellationToken ct) =>
        discoveryPreferences.UpsertAsync(Actor, request, ct);

    [HttpGet("trip-match")]
    public Task<TripMatchService.State> TripMatchState([FromServices] TripMatchService matches, CancellationToken ct) =>
        matches.GetStateAsync(Actor, ct);

    [HttpPut("trip-match/consent")]
    public Task<TripMatchService.State> EnableTripMatch([FromServices] TripMatchService matches,
        [FromBody] TripMatchService.ConsentRequest request, CancellationToken ct) =>
        matches.EnableAsync(Actor, request, ct);

    [HttpDelete("trip-match/consent")]
    public async Task<IActionResult> DisableTripMatch([FromServices] TripMatchService matches, CancellationToken ct)
    {
        await matches.DisableAsync(Actor, ct);
        return NoContent();
    }

    [HttpGet("trip-match/{tripId:guid}")]
    public Task<TripMatchService.Results> FindTripMatches(Guid tripId, [FromServices] TripMatchService matches, CancellationToken ct) =>
        matches.SearchAsync(Actor, tripId, ct);

    [HttpGet("near-me")]
    public Task<NearMeService.State> NearMeState([FromServices] NearMeService nearby, CancellationToken ct) =>
        nearby.GetStateAsync(Actor, ct);

    [HttpPut("near-me/consent")]
    public Task<NearMeService.State> EnableNearMe([FromServices] NearMeService nearby,
        [FromBody] NearMeService.ConsentRequest request, CancellationToken ct) =>
        nearby.EnableAsync(Actor, request, ct);

    [HttpDelete("near-me/consent")]
    public async Task<IActionResult> DisableNearMe([FromServices] NearMeService nearby, CancellationToken ct)
    {
        await nearby.DisableAsync(Actor, ct);
        return NoContent();
    }

    [HttpGet("near-me/travelers")]
    public Task<NearMeService.Results> FindNearbyTravelers([FromServices] NearMeService nearby, CancellationToken ct) =>
        nearby.SearchAsync(Actor, ct);

    [HttpGet("travelers")]
    public Task<TravelerDiscoveryPageDto> Discover(
        [FromQuery] TravelerSearchRequestDto request,
        CancellationToken ct) =>
        service.DiscoverTravelersAsync(Actor, request, ct);

    [HttpGet("travelers/{travelerId:guid}")]
    public async Task<ActionResult<TravelerProfileDto>> Profile(
        Guid travelerId, CancellationToken ct)
    {
        var result = await service.GetTravelerAsync(
            Actor, travelerId, ct);

        if (result is null)
            return NotFound();

        return Ok(result);
    }

    [HttpPost("requests")]
    public Task<ConnectionRequestResponseDto> SendRequest(
        [FromBody] CreateConnectionRequestDto request,
        CancellationToken ct) =>
        service.SendRequestAsync(Actor, request, ct);

    [HttpGet("requests")]
    public Task<IReadOnlyList<ConnectionRequestResponseDto>>
        Requests(CancellationToken ct) =>
        service.GetRequestsAsync(Actor, ct);

    [HttpPost("requests/{requestId:guid}/accept")]
    public Task<AcceptConnectionRequestResponseDto> Accept(
        Guid requestId,
        [FromBody] RequestActionDto request,
        CancellationToken ct) =>
        service.AcceptRequestAsync(
            Actor, requestId, request, ct);

    [HttpPost("requests/{requestId:guid}/decline")]
    public Task<ConnectionRequestResponseDto> Decline(
        Guid requestId,
        [FromBody] RequestActionDto request,
        CancellationToken ct) =>
        service.DeclineRequestAsync(
            Actor, requestId, request, ct);

    [HttpPost("requests/{requestId:guid}/cancel")]
    public Task<ConnectionRequestResponseDto> Cancel(
        Guid requestId,
        [FromBody] RequestActionDto request,
        CancellationToken ct) =>
        service.CancelRequestAsync(
            Actor, requestId, request, ct);

    [HttpGet("connections")]
    public Task<IReadOnlyList<ConnectionResponseDto>>
        Connections(CancellationToken ct) =>
        service.GetConnectionsAsync(Actor, ct);

    [HttpPost("connections/{connectionId:guid}/disconnect")]
    public async Task<IActionResult> Disconnect(
        Guid connectionId, CancellationToken ct)
    {
        await service.DisconnectAsync(
            Actor, connectionId, ct);

        await publisher.RevokeConversationAsync(
            connectionId);

        return NoContent();
    }

    [HttpPost("blocks")]
    public async Task<IActionResult> Block(
        [FromBody] BlockTravelerRequestDto request,
        CancellationToken ct)
    {
        var actor = Actor;

        await service.BlockTravelerAsync(
            actor, request, ct);

        await publisher.RevokePairAsync(
            actor, request.TravelerId!.Value);

        return NoContent();
    }

    [HttpDelete("blocks/{travelerId:guid}")]
    public async Task<IActionResult> Unblock(
        Guid travelerId, CancellationToken ct)
    {
        await service.UnblockTravelerAsync(
            Actor, travelerId, ct);

        return NoContent();
    }

    [HttpGet("blocks")]
    public Task<IReadOnlyList<BlockedTravelerDto>>
        Blocks(CancellationToken ct) =>
        service.GetBlockedTravelersAsync(Actor, ct);

    [HttpPost("reports")]
    public Task<ReportTravelerResponseDto> Report(
        [FromBody] ReportTravelerRequestDto request,
        CancellationToken ct) =>
        service.ReportTravelerAsync(Actor, request, ct);
}