using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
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
[Route("api/v1/connect-me/chat")]
public sealed class ConnectMeMessagesController(
    IMessageService service,
    ConnectMeSignalRPublisher publisher) : ControllerBase
{
    private Guid Actor =>
        ConnectMeApiAttribute.GetActor(User);

    /// <summary>
    /// Uploads one photo or PDF for a conversation. The returned attachment id goes into
    /// POST messages (kind Image or Pdf). Only the uploader can attach it, only in that
    /// conversation, and only once.
    /// </summary>
    [HttpPost("attachments")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(15 * 1024 * 1024)]
    public async Task<IActionResult> UploadAttachment(
        [FromForm] ChatAttachmentUploadForm form,
        [FromServices] IChatAttachmentService attachments,
        CancellationToken ct)
    {
        if (form.File is null || form.ConnectionId is null || string.IsNullOrWhiteSpace(form.Kind))
        {
            return Problem(statusCode: 400, title: "A conversation, a kind and a file are required.");
        }

        try
        {
            await using var stream = form.File.OpenReadStream();
            var result = await attachments.UploadAsync(
                Actor, form.ConnectionId.Value, form.Kind,
                new Solo_Mate_backend.Interfaces.Services.ServiceProviders.ProviderUpload(
                    form.File.FileName, form.File.ContentType, form.File.Length, stream),
                ct);

            return StatusCode(StatusCodes.Status201Created, result);
        }
        catch (ChatAttachmentException error)
        {
            return Problem(statusCode: error.Status, title: error.Message);
        }
    }

    /// <summary>Reads an attachment back; only the two participants of its conversation.</summary>
    [HttpGet("attachments/{attachmentId:guid}")]
    public async Task<IActionResult> DownloadAttachment(
        Guid attachmentId,
        [FromServices] IChatAttachmentService attachments,
        CancellationToken ct)
    {
        try
        {
            var content = await attachments.OpenAsync(Actor, attachmentId, ct);
            Response.Headers["X-Content-Type-Options"] = "nosniff";

            return File(content.Content, content.MimeType);
        }
        catch (ChatAttachmentException error)
        {
            return Problem(statusCode: error.Status, title: error.Message);
        }
    }

    [HttpGet("inbox")]
    public Task<ChatInboxPageDto> Inbox(
        [FromQuery] ChatInboxRequestDto request,
        CancellationToken ct) =>
        service.GetInboxAsync(Actor, request, ct);

    [HttpGet("connections/{connectionId:guid}/messages")]
    public Task<MessageHistoryPageDto> History(
        Guid connectionId,
        [FromQuery] MessageHistoryRequestDto request,
        CancellationToken ct) =>
        service.GetMessagesAsync(
            Actor, connectionId, request, ct);

    // Resolve only the provider references present in an authorized shared message.
    // No private trip lookup and no persistence of Google content.
    [HttpGet("connections/{connectionId:guid}/shared-trip/{sequence:long}")]
    public async Task<IActionResult> SharedTripPlaces(Guid connectionId, long sequence,
        [FromServices] Solo_Mate_backend.Data.AppDbContext db, CancellationToken ct)
    {
        if (sequence <= 0) return NotFound();
        var page = await service.GetMessagesAsync(Actor, connectionId,
            new MessageHistoryRequestDto { AfterSequence = sequence - 1, Limit = 1 }, ct);
        var message = page.Messages.SingleOrDefault(m => m.Sequence == sequence &&
            !m.IsDeleted && m.Kind == "TripShare" && m.TripShare != null);
        if (message?.TripShare is null) return NotFound();
        var ids = message.TripShare.Days.SelectMany(d => d.Places)
            .Where(p => p.Name == "Google Maps place reference")
            .Select(p => p.AttractionId).Distinct().ToArray();
        var references = await db.Attractions.IgnoreQueryFilters().AsNoTracking()
            .Where(a => ids.Contains(a.AttractionId) && a.GooglePlaceId != null)
            .Select(a => new { a.AttractionId, a.GooglePlaceId }).ToListAsync(ct);
        var provider = HttpContext.RequestServices.GetService<Solo_Mate_backend.Interfaces.Services.IPlaceDetailsProvider>();
        using var limiter = new SemaphoreSlim(4);
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(ct);
        budget.CancelAfter(TimeSpan.FromSeconds(20));
        var results = await Task.WhenAll(references.Select(async reference =>
        {
            var placeId = reference.GooglePlaceId!;
            string name = "";
            IReadOnlyList<Solo_Mate_backend.Interfaces.Services.PlaceAttribution> attributions =
                Array.Empty<Solo_Mate_backend.Interfaces.Services.PlaceAttribution>();
            if (provider != null)
            {
                try
                {
                    await limiter.WaitAsync(budget.Token);
                    try
                    {
                        var place = await provider.GetPlaceAsync(placeId, budget.Token);
                        if (place.Status == "Available" && place.PlaceId == placeId)
                        {
                            name = place.DisplayName ?? "";
                            attributions = place.Attributions;
                        }
                    }
                    finally { limiter.Release(); }
                }
                catch (OperationCanceledException) when (!ct.IsCancellationRequested) { }
                catch (HttpRequestException) { }
                catch (System.ComponentModel.DataAnnotations.ValidationException) { }
            }
            return new { reference.AttractionId, PlaceId = placeId, Name = name, Attributions = attributions };
        }));
        return Ok(new { Places = results });
    }

    // Import only an itinerary that the authenticated recipient can read in chat.
    // The ordinary trip writer creates fresh trip/day/stop identities and Pending statuses.
    [HttpPost("connections/{connectionId:guid}/shared-trip/{sequence:long}/save")]
    public async Task<IActionResult> SaveSharedTrip(Guid connectionId, long sequence,
        [FromBody] SaveSharedTripRequest request,
        [FromServices] Solo_Mate_backend.Data.AppDbContext db,
        [FromServices] Solo_Mate_backend.Interfaces.Services.ITripPlanningCaller caller,
        [FromServices] Solo_Mate_backend.Interfaces.Repositories.ITripWriteRepository writer,
        CancellationToken ct)
    {
        var actor = Actor;
        if (await caller.ResolveTravelerUserIdAsync(User, ct) != actor) return Forbid();
        if (sequence <= 0) return NotFound();
        var page = await service.GetMessagesAsync(actor, connectionId,
            new MessageHistoryRequestDto { AfterSequence = sequence - 1, Limit = 1 }, ct);
        var message = page.Messages.SingleOrDefault(m => m.Sequence == sequence &&
            m.SenderId != actor && !m.IsDeleted && m.Kind == "TripShare" && m.TripShare != null);
        if (message?.TripShare is not { } snapshot) return NotFound();
        try
        {
            var start = request.StartDate ?? snapshot.StartDate;
            var duration = snapshot.EndDate.DayNumber - snapshot.StartDate.DayNumber + 1;
            if (duration < 1 || duration > 7 || start > DateOnly.MaxValue.AddDays(-duration))
                return Problem(statusCode: 400, title: "Invalid shared trip dates.");
            var end = start.AddDays(duration - 1);
            Solo_Mate_backend.Services.TripPlanning.TripDateRules.ValidateNewTripStart(start);
            var districts = await db.Districts.AsNoTracking()
                .Where(d => d.IsActive && d.Name == snapshot.DistrictName).ToListAsync(ct);
            if (districts.Count != 1) return Problem(statusCode: 422, title: "The shared district is unavailable.");
            var district = districts[0];
            var publicName = district.Name.Trim().ToLowerInvariant() switch
            {
                "colombo" => "Colombo Fort", "galle" => "Galle Fort", "kandy" => "Kandy city",
                "digamadulla" => "Ampara", "killinochchi" => "Kilinochchi", "moneragala" => "Monaragala",
                "mullaittivu" => "Mullaitivu", "nuwara-eliya" => "Nuwara Eliya",
                "ratnapure" => "Ratnapura", "kegalla" => "Kegalle", _ => district.Name
            };
            var anchors = await db.Locations.AsNoTracking().Where(l => l.IsActive &&
                l.DistrictId == district.DistrictId).OrderBy(l => l.LocationId).ToListAsync(ct);
            var anchor = anchors.FirstOrDefault(l => string.Equals(l.Name, publicName, StringComparison.OrdinalIgnoreCase))
                ?? anchors.FirstOrDefault(l => l.Name.Contains("center", StringComparison.OrdinalIgnoreCase) ||
                    l.Name.Contains("centre", StringComparison.OrdinalIgnoreCase)) ?? anchors.FirstOrDefault();
            if (anchor is null) return Problem(statusCode: 422, title: "No public starting point is available for this district.");
            var ids = snapshot.Days.SelectMany(d => d.Places).Select(p => p.AttractionId).ToArray();
            if (ids.Length == 0 || ids.Length != snapshot.PlaceCount || ids.Distinct().Count() != ids.Length)
                return Problem(statusCode: 422, title: "The shared itinerary is incomplete.");
            var attractions = await db.Attractions.IgnoreQueryFilters().AsNoTracking()
                .Where(a => ids.Contains(a.AttractionId) && a.IsActive &&
                    db.Districts.Any(d => d.DistrictId == a.DistrictId && d.IsActive)).ToDictionaryAsync(a => a.AttractionId, ct);
            if (attractions.Count != ids.Length) return Problem(statusCode: 422, title: "One or more shared places are no longer available.");
            var days = new List<Solo_Mate_backend.Services.TripPlanning.TripWriteDay>();
            var schedule = new List<Solo_Mate_backend.Services.TripPlanning.TripWriteDaySchedule>();
            var offset = TimeSpan.FromMinutes(330);
            var dateShift = start.DayNumber - snapshot.StartDate.DayNumber;
            foreach (var day in snapshot.Days.OrderBy(d => d.DayNumber))
            {
                if (day.DayNumber < 1 || day.DayNumber > duration ||
                    day.Date != snapshot.StartDate.AddDays(day.DayNumber - 1))
                    return Problem(statusCode: 422, title: "Invalid shared itinerary day.");
                if (day.Places.Count == 0) continue; // normal writer stores only non-empty days
                var stops = new List<Solo_Mate_backend.Services.TripPlanning.TripWriteStop>();
                var times = new List<Solo_Mate_backend.Services.TripPlanning.TripWriteStopSchedule>();
                foreach (var place in day.Places)
                {
                    if (place.PlannedArrivalUtc is not DateTimeOffset arrival || place.VisitMinutes <= 0)
                        return Problem(statusCode: 422, title: "The shared itinerary has missing visit times.");
                    var attraction = attractions[place.AttractionId];
                    var shifted = arrival.AddDays(dateShift).ToUniversalTime();
                    stops.Add(new(place.AttractionId, stops.Count + 1, place.VisitMinutes, null, attraction.GooglePlaceId));
                    times.Add(new(place.AttractionId, shifted, shifted.AddMinutes(place.VisitMinutes)));
                }
                days.Add(new(day.DayNumber, start.AddDays(day.DayNumber - 1), stops));
                // Use the copied first arrival as the earliest possible day start, capped at the standard 08:00.
                var first = TimeOnly.FromDateTime(times[0].PlannedArrivalUtc!.Value.ToOffset(offset).DateTime);
                var dailyStart = new TimeOnly(8, 0);
                schedule.Add(new(day.DayNumber, first < dailyStart ? first : dailyStart, times));
            }
            var point = new Solo_Mate_backend.Services.TripPlanning.TripWriteLocation(anchor.Latitude, anchor.Longitude, "manual");
            var plan = new Solo_Mate_backend.Services.TripPlanning.TripWritePlan(snapshot.Title,
                district.DistrictId, point, point, start, end, "DRIVE", Array.Empty<Guid>(), days, null);
            var result = await writer.CreateAsync(actor, plan, schedule, ct);
            if (result.Outcome != Solo_Mate_backend.Interfaces.Repositories.TripWriteOutcome.Success || result.TripId is not Guid tripId)
                return Problem(statusCode: 409, title: "The shared trip could not be saved.");
            return StatusCode(201, new { TripId = tripId });
        }
        catch (System.ComponentModel.DataAnnotations.ValidationException error)
        {
            return Problem(statusCode: 422, title: error.Message);
        }
    }

    public sealed class SaveSharedTripRequest
    {
        public DateOnly? StartDate { get; init; }
    }

    [HttpPost("messages")]
    public async Task<MessageResponseDto> Send(
        [FromBody] SendMessageRequestDto request,
        CancellationToken ct)
    {
        var actor = Actor;

        var result = await service.SendMessageAsync(
            actor, request, ct);

        await publisher.RefreshConversationAsync(
            actor, result.ConnectionId);

        return result;
    }

    [HttpPut("messages/{messageId:guid}")]
    public async Task<MessageResponseDto> Edit(
        Guid messageId,
        [FromBody] EditMessageRequestDto request,
        CancellationToken ct)
    {
        var actor = Actor;

        var result = await service.EditMessageAsync(
            actor, messageId, request, ct);

        await publisher.RefreshConversationAsync(
            actor, result.ConnectionId);

        return result;
    }

    [HttpPost("messages/{messageId:guid}/forward")]
    public async Task<MessageResponseDto> Forward(
        Guid messageId,
        [FromBody] ForwardMessageRequestDto request,
        CancellationToken ct)
    {
        var actor = Actor;

        var result = await service.ForwardMessageAsync(
            actor, messageId, request, ct);

        await publisher.RefreshConversationAsync(
            actor, result.ConnectionId);

        return result;
    }

    [HttpPost("messages/{messageId:guid}/delete-for-me")]
    public Task<MutationResultDto> DeleteForMe(
        Guid messageId,
        [FromBody] MutationOperationRequestDto request,
        CancellationToken ct) =>
        service.DeleteForMeAsync(
            Actor, messageId, request, ct);

    [HttpPost("receipts/delivered")]
    public async Task<IActionResult> Delivered(
        [FromBody] MessageReceiptRequestDto request,
        CancellationToken ct)
    {
        var actor = Actor;

        await service.MarkDeliveredAsync(
            actor, request, ct);

        await publisher.RefreshMessageAsync(
            actor, request.MessageId!.Value);

        return NoContent();
    }

    [HttpPost("receipts/read")]
    public async Task<IActionResult> Read(
        [FromBody] MarkMessagesReadRequestDto request,
        CancellationToken ct)
    {
        var actor = Actor;

        await service.MarkReadAsync(
            actor, request, ct);

        await publisher.RefreshConversationAsync(
            actor, request.ConnectionId!.Value);

        return NoContent();
    }

    [HttpPatch("connections/{connectionId:guid}/preferences")]
    public Task<ChatPreferencesResponseDto> Preferences(
        Guid connectionId,
        [FromBody] VersionedChatPreferencesRequestDto request,
        CancellationToken ct) =>
        service.UpdateChatPreferencesAsync(
            Actor, connectionId, request, ct);

    [HttpPost("connections/{connectionId:guid}/clear")]
    public Task<MutationResultDto> Clear(
        Guid connectionId,
        [FromBody] ChatMutationRequestDto request,
        CancellationToken ct) =>
        service.ClearChatAsync(
            Actor, connectionId, request, ct);

    [HttpPost("connections/{connectionId:guid}/delete")]
    public Task<MutationResultDto> Delete(
        Guid connectionId,
        [FromBody] ChatMutationRequestDto request,
        CancellationToken ct) =>
        service.DeleteChatAsync(
            Actor, connectionId, request, ct);

    [HttpGet("connections/{connectionId:guid}/changes")]
    public Task<ChangeFeedPageDto> Changes(
        Guid connectionId,
        [FromQuery] ChangeFeedRequestDto request,
        CancellationToken ct) =>
        service.GetChangesAsync(
            Actor, connectionId, request, ct);
}
public sealed class ChatAttachmentUploadForm
{
    public Guid? ConnectionId { get; init; }

    /// <summary>Image or Pdf.</summary>
    public string? Kind { get; init; }

    public IFormFile? File { get; init; }
}
