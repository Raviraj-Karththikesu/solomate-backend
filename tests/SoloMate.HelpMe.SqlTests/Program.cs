using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Solo_Mate_backend.DTOs.HelpMe;
using Solo_Mate_backend.DTOs.HelpMe.Requests;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Interfaces.Services.HelpMe;
using Solo_Mate_backend.Services.HelpMe.Application;
using SoloMate.HelpMe.SqlTests;
using L = Solo_Mate_backend.Services.HelpMe.Lifecycle;

// HelpMe persistence-backed lifecycle tests (Task 03 HT-01..HT-14) against a
// freshly created, uniquely named LocalDB catalogue. Synthetic data only.
// The catalogue is left in place for inspection (no automatic drop).
var passed = 0;
var failures = new List<string>();
void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException(name);
    passed++;
    Console.WriteLine("PASS " + name);
}

var connection = await Fixture.CreateDatabaseAsync();
var clock = new ManualClock();
await using var services = Fixture.BuildServices(connection, clock);
var seed = new Seeder(services, clock);
var admin = await seed.UserAsync("admin", UserRole.SystemAdministrator);

async Task<R> Use<T, R>(Func<T, Task<R>> call) where T : notnull
{
    await using var scope = services.CreateAsyncScope();
    return await call(scope.ServiceProvider.GetRequiredService<T>());
}

async Task<string> Code(Func<Task> call)
{
    try { await call(); return "NONE"; }
    catch (HelpMeOperationException e) { return e.Code; }
}

var keyCounter = 0;
string Key() => $"test-key-{++keyCounter:D4}-{Guid.NewGuid():N}";
(double, double) Near((double Lat, double Lon) b, double km) => (b.Lat + km / 111.2, b.Lon);
(double, double) Cluster(int k) => (6.0 + k * 0.6, 80.5);

CreateHelpRequestDto NewRequest((double Lat, double Lon) at, string key, string category = "DIRECTIONS",
    string details = "Need directions to the nearest bus station, please.") => new()
{
    CategoryCode = category, Urgency = "NORMAL", Details = details, LocationLabel = "Near Ella town",
    Latitude = at.Lat, Longitude = at.Lon, LocationCapturedAt = clock.GetUtcNow().AddSeconds(-5),
    LocationSharingConsent = true, IdempotencyKey = key
};

Task<int> OutboxCount(string type, Guid requestId) =>
    seed.QueryAsync(db => db.OutboxEvents.CountAsync(e => e.EventType == type && e.AggregateId == requestId));

var scenarios = new List<(string Name, Func<Task> Run)>();

// ---------------- Configuration ----------------
scenarios.Add(("registration fails closed", async () =>
{
    foreach (var (label, overrides) in new (string, Dictionary<string, string?>)[]
    {
        ("no categories", new() { ["HelpMe:Categories:0"] = null, ["HelpMe:Categories:1"] = null, ["HelpMe:Categories:2"] = null }),
        ("lowercase category", new() { ["HelpMe:Categories:0"] = "directions" }),
        ("no JWT runtime", new() { ["Jwt:Enabled"] = "false" })
    })
    {
        try { await using var _ = Fixture.BuildServices(connection, clock, overrides); Check(false, "accepted " + label); }
        catch (InvalidOperationException e) when (!e.Message.StartsWith("accepted")) { Check(true, "registration rejected: " + label); }
    }
    await Task.CompletedTask;
}));

scenarios.Add(("search distances come from configuration", async () =>
{
    double[] Radii(Dictionary<string, string?>? overrides)
    {
        using var built = Fixture.BuildServices(connection, clock, overrides);
        return built.GetRequiredService<HelpMeModuleOptions>().Matching.SearchRadiiKm.ToArray();
    }
    Check(Radii(null).SequenceEqual(new[] { 2.0, 5.0, 10.0 }), "default search distances 2/5/10 km");
    var wide = Radii(new() { ["HelpMe:Matching:SearchRadiiKm:0"] = "5", ["HelpMe:Matching:SearchRadiiKm:1"] = "20", ["HelpMe:Matching:SearchRadiiKm:2"] = "40" });
    Check(wide.SequenceEqual(new[] { 5.0, 20.0, 40.0 }), "configured search distances 5/20/40 km");
    try { Radii(new() { ["HelpMe:Matching:SearchRadiiKm:0"] = "20", ["HelpMe:Matching:SearchRadiiKm:1"] = "5" }); Check(false, "accepted shrinking distances"); }
    catch (ArgumentException) { Check(true, "shrinking search distances rejected"); }
    await Task.CompletedTask;
}));

// ---------------- HT-01 / HT-02 create + eligibility ----------------
Guid ht01Request = Guid.Empty, ht01Helper = Guid.Empty, ht01Requester = Guid.Empty;
scenarios.Add(("HT-01/HT-02 create and eligibility filtering", async () =>
{
    var c = Cluster(1);
    ht01Requester = await seed.UserAsync("requester1");
    ht01Helper = await seed.UserAsync("eligible", helping: true, skill: "DIRECTIONS", location: Near(c, 1));
    var far = await seed.UserAsync("far", helping: true, skill: "DIRECTIONS", location: Near(c, 8));
    var blocked = await seed.UserAsync("blocked", helping: true, skill: "DIRECTIONS", location: Near(c, 1));
    await seed.BlockAsync(ht01Requester, blocked);
    var restricted = await seed.UserAsync("restricted", helping: true, skill: "DIRECTIONS", location: Near(c, 1));
    await seed.RestrictAsync(restricted, admin);
    var stale = await seed.UserAsync("stale", helping: true, skill: "DIRECTIONS", location: Near(c, 1), locationAge: TimeSpan.FromMinutes(5));
    var modeOff = await seed.UserAsync("modeoff", helping: false, skill: "DIRECTIONS", location: Near(c, 1));
    var wrongSkill = await seed.UserAsync("wrongskill", helping: true, skill: "LANGUAGE", location: Near(c, 1));
    var noPush = await seed.UserAsync("nopush", helping: true, skill: "DIRECTIONS", location: Near(c, 1.5), push: false);

    var invalidCategory = await Code(() => Use<IHelpRequestService, object>(async s =>
        await s.CreateAsync(ht01Requester, NewRequest(c, Key(), category: "MEDICAL"), default)));
    Check(invalidCategory == "VALIDATION_FAILED", "unapproved category rejected (400)");
    var shortDetails = await Code(() => Use<IHelpRequestService, object>(async s =>
        await s.CreateAsync(ht01Requester, NewRequest(c, Key(), details: "help"), default)));
    Check(shortDetails == "VALIDATION_FAILED", "description under 10 characters rejected");
    var unknown = await Code(() => Use<IHelpRequestService, object>(async s =>
        await s.CreateAsync(Guid.NewGuid(), NewRequest(c, Key()), default)));
    Check(unknown == "ACCOUNT_NOT_ELIGIBLE", "unknown account cannot create");
    var wrongRole = await Code(() => Use<IHelpRequestService, object>(async s =>
        await s.CreateAsync(admin, NewRequest(c, Key()), default)));
    Check(wrongRole == "ACCOUNT_NOT_ELIGIBLE", "non-traveler role cannot create");

    var created = await Use<IHelpRequestService, Solo_Mate_backend.DTOs.HelpMe.Responses.HelpRequestResponseDto>(s =>
        s.CreateAsync(ht01Requester, NewRequest(c, Key()), default));
    ht01Request = created.RequestId;
    Check(created.Status == L.HelpRequestStatus.WaitingAcceptance, "request matched in round 1 -> WAITING_ACCEPTANCE");
    Check(created.Location?.AccessLevel != Solo_Mate_backend.Services.HelpMe.Location.LocationAccessLevel.Precise &&
          created.Location?.Latitude is null, "response never exposes precise coordinates");

    var offered = await seed.QueryAsync(db => db.HelpOffers.Where(o => o.HelpRequestId == ht01Request)
        .Select(o => o.HelperUserId).ToListAsync());
    Check(offered.Contains(ht01Helper) && offered.Contains(noPush), "eligible in-radius helpers offered");
    foreach (var (id, label) in new[] { (far, "out-of-radius"), (blocked, "blocked"), (restricted, "restricted"),
                 (stale, "stale-location"), (modeOff, "helping-mode-off"), (wrongSkill, "category-mismatch"),
                 (ht01Requester, "self") })
        Check(!offered.Contains(id), $"{label} helper excluded");
    Check(await OutboxCount("help.offer.created", ht01Request) == 1, "offer push queued only for push-consented helper");
    Check(await OutboxCount("help.request.available", ht01Request) == 1, "request-available event queued once");
    var history = await Use<IHelpRequestTimelineService, IReadOnlyList<Solo_Mate_backend.DTOs.HelpMe.Responses.HelpStatusHistoryResponseDto>>(
        s => s.GetEventsAsync(ht01Requester, ht01Request, default));
    Check(history.Count == 2 && history[0].ToStatus == L.HelpRequestStatus.Searching &&
          history[1].ToStatus == L.HelpRequestStatus.WaitingAcceptance, "append-only history SEARCHING -> WAITING_ACCEPTANCE");

    var helpers = await Use<IHelperDiscoveryService, IReadOnlyList<Solo_Mate_backend.DTOs.HelpMe.Responses.NearbyHelperResponseDto>>(
        s => s.DiscoverAsync(ht01Requester, new DiscoverHelpersRequestDto { RequestId = ht01Request }, default));
    Check(helpers.Count == 2 && helpers.All(h => h.DistanceType == "STRAIGHT_LINE" && h.ApproximateDistanceKm >= 0.5),
        "discovery returns real eligible count with approximate straight-line distance");
    var foreign = await Code(() => Use<IHelpRequestService, object>(async s => await s.GetAsync(ht01Helper, ht01Request, default)));
    Check(foreign == "NOT_FOUND", "other traveler cannot read the request (404)");
}));

// ---------------- Idempotency, workload, rollback ----------------
scenarios.Add(("idempotency, one-active-request and rollback", async () =>
{
    var c = Cluster(2);
    var requester = await seed.UserAsync("requester2");
    var key = Key();
    var first = await Use<IHelpRequestService, Guid>(async s => (await s.CreateAsync(requester, NewRequest(c, key), default)).RequestId);
    var replay = await Use<IHelpRequestService, Guid>(async s => (await s.CreateAsync(requester, NewRequest(c, key), default)).RequestId);
    Check(first == replay, "identical retry replays the committed request");
    Check(await seed.QueryAsync(db => db.HelpRequests.CountAsync(r => r.RequesterUserId == requester)) == 1, "replay created no second row");
    var conflict = await Code(() => Use<IHelpRequestService, object>(async s =>
        await s.CreateAsync(requester, NewRequest(c, key, details: "A different situation description."), default)));
    Check(conflict == "IDEMPOTENCY_KEY_REUSED", "same key with different payload -> 409");
    var rolledBackKey = Key();
    var second = await Code(() => Use<IHelpRequestService, object>(async s => await s.CreateAsync(requester, NewRequest(c, rolledBackKey), default)));
    Check(second == "ACTIVE_REQUEST_EXISTS", "second active request rejected (one nonterminal request)");
    Check(await seed.QueryAsync(db => db.IdempotencyOperations.CountAsync(o => o.IdempotencyKey == rolledBackKey)) == 0,
        "rolled-back operation left no idempotency record");
    Check(await seed.QueryAsync(db => db.HelpStatusHistories.CountAsync(h => h.HelpRequestId == first)) >= 1 &&
          await seed.QueryAsync(db => db.HelpRequests.CountAsync(r => r.RequesterUserId == requester)) == 1,
        "rollback persisted nothing for the rejected request");
}));

// ---------------- HT-03 concurrent accept ----------------
scenarios.Add(("HT-03 two simultaneous accepts create one assignment", async () =>
{
    var c = Cluster(3);
    var requester = await seed.UserAsync("requester3");
    var a = await seed.UserAsync("racerA", helping: true, skill: "TRANSPORT", location: Near(c, 0.5));
    var b = await seed.UserAsync("racerB", helping: true, skill: "TRANSPORT", location: Near(c, 0.7));
    var request = await Use<IHelpRequestService, Guid>(async s => (await s.CreateAsync(requester,
        NewRequest(c, Key(), category: "TRANSPORT"), default)).RequestId);
    var offers = await seed.QueryAsync(db => db.HelpOffers.Where(o => o.HelpRequestId == request).ToListAsync());
    Check(offers.Count == 2, "both racers received offers");

    async Task<string> Accept(Guid helper)
    {
        var offer = offers.Single(o => o.HelperUserId == helper);
        return await Code(() => Use<IHelpOfferService, object>(async s => await s.RespondAsync(helper,
            new RespondToHelpOfferRequestDto
            {
                OfferId = offer.Id, Accept = true, ExpectedVersion = Convert.ToBase64String(offer.RowVersion),
                IdempotencyKey = Key()
            }, default)));
    }
    var results = await Task.WhenAll(Accept(a), Accept(b));
    Check(results.Count(r => r == "NONE") == 1, "exactly one accept wins");
    Check(results.Count(r => r is "HELP_REQUEST_ALREADY_ASSIGNED" or "CONCURRENCY_CONFLICT" or "INVALID_STATE") == 1,
        $"loser receives 409 ({string.Join(",", results)})");
    Check(await seed.QueryAsync(db => db.HelpAssignments.CountAsync(x => x.HelpRequestId == request)) == 1, "one assignment row");
    var statuses = await seed.QueryAsync(db => db.HelpOffers.Where(o => o.HelpRequestId == request).Select(o => o.Status).ToListAsync());
    Check(statuses.Count(s => s == HelpOfferStatus.Accepted) == 1 && statuses.Count(s => s == HelpOfferStatus.Withdrawn) == 1,
        "losing offer withdrawn");
    Check(await OutboxCount("help.assignment.created", request) == 1, "assignment notification queued once");
}));

// ---------------- HT-05 / HT-07 / HT-10 full lifecycle ----------------
scenarios.Add(("HT-05/HT-07 progress, completion and feedback", async () =>
{
    var offer = await seed.QueryAsync(db => db.HelpOffers.SingleAsync(o => o.HelpRequestId == ht01Request && o.HelperUserId == ht01Helper));
    var stale = await Code(() => Use<IHelpOfferService, object>(async s => await s.RespondAsync(ht01Helper,
        new RespondToHelpOfferRequestDto { OfferId = offer.Id, Accept = true, ExpectedVersion = "AAAAAAAAAAE=", IdempotencyKey = Key() }, default)));
    Check(stale == "VERSION_CONFLICT", "stale offer version rejected");
    var wrongHelper = await Code(() => Use<IHelpOfferService, object>(async s => await s.RespondAsync(ht01Requester,
        new RespondToHelpOfferRequestDto { OfferId = offer.Id, Accept = true, ExpectedVersion = Convert.ToBase64String(offer.RowVersion), IdempotencyKey = Key() }, default)));
    Check(wrongHelper == "NOT_FOUND", "non-recipient cannot respond (404)");

    var accepted = await Use<IHelpOfferService, Solo_Mate_backend.DTOs.HelpMe.Responses.HelpOfferResponseDto>(s => s.RespondAsync(ht01Helper,
        new RespondToHelpOfferRequestDto { OfferId = offer.Id, Accept = true, ExpectedVersion = Convert.ToBase64String(offer.RowVersion), IdempotencyKey = Key() }, default));
    Check(accepted.Status == L.HelpOfferStatus.Accepted, "offer accepted");
    var request = await Use<IHelpRequestService, Solo_Mate_backend.DTOs.HelpMe.Responses.HelpRequestResponseDto>(s => s.GetAsync(ht01Requester, ht01Request, default));
    Check(request.Status == L.HelpRequestStatus.Accepted && request.Assignment is not null, "request ACCEPTED with assignment");
    var assignment = request.Assignment!;

    var byRequester = await Code(() => Use<IHelpAssignmentService, object>(async s => await s.UpdateProgressAsync(ht01Requester,
        new UpdateAssignmentProgressRequestDto { AssignmentId = assignment.AssignmentId, NewStatus = L.AssignmentStatus.OnTheWay, ExpectedVersion = assignment.Version, IdempotencyKey = Key() }, default)));
    Check(byRequester == "NOT_FOUND", "requester cannot set ON_THE_WAY");
    var skip = await Code(() => Use<IHelpAssignmentService, object>(async s => await s.UpdateProgressAsync(ht01Helper,
        new UpdateAssignmentProgressRequestDto { AssignmentId = assignment.AssignmentId, NewStatus = L.AssignmentStatus.Arrived, ExpectedVersion = assignment.Version, IdempotencyKey = Key() }, default)));
    Check(skip == "INVALID_STATE", "ARRIVED cannot skip ON_THE_WAY");
    var earlyComplete = await Code(() => Use<IHelpRequestService, object>(async s => await s.CompleteAsync(ht01Requester,
        new CompleteHelpRequestDto { RequestId = ht01Request, ExpectedVersion = request.Version, IdempotencyKey = Key() }, default)));
    Check(earlyComplete == "INVALID_STATE", "completion before arrival rejected");

    var onTheWay = await Use<IHelpAssignmentService, Solo_Mate_backend.DTOs.HelpMe.Responses.AssignmentResponseDto>(s => s.UpdateProgressAsync(ht01Helper,
        new UpdateAssignmentProgressRequestDto { AssignmentId = assignment.AssignmentId, NewStatus = L.AssignmentStatus.OnTheWay, ExpectedVersion = assignment.Version, IdempotencyKey = Key() }, default));
    var arrived = await Use<IHelpAssignmentService, Solo_Mate_backend.DTOs.HelpMe.Responses.AssignmentResponseDto>(s => s.UpdateProgressAsync(ht01Helper,
        new UpdateAssignmentProgressRequestDto { AssignmentId = assignment.AssignmentId, NewStatus = L.AssignmentStatus.Arrived, ExpectedVersion = onTheWay.Version, IdempotencyKey = Key() }, default));
    Check(onTheWay.Status == L.AssignmentStatus.OnTheWay && arrived.Status == L.AssignmentStatus.Arrived && arrived.ArrivedAt is not null,
        "assigned helper sets ON_THE_WAY then ARRIVED");

    request = await Use<IHelpRequestService, Solo_Mate_backend.DTOs.HelpMe.Responses.HelpRequestResponseDto>(s => s.GetAsync(ht01Requester, ht01Request, default));
    Check(request.Status == L.HelpRequestStatus.Arrived, "request status synchronized to ARRIVED");
    var helperComplete = await Code(() => Use<IHelpRequestService, object>(async s => await s.CompleteAsync(ht01Helper,
        new CompleteHelpRequestDto { RequestId = ht01Request, ExpectedVersion = request.Version, IdempotencyKey = Key() }, default)));
    Check(helperComplete == "NOT_FOUND", "helper cannot confirm completion");
    var completeKey = Key();
    var completed = await Use<IHelpRequestService, Solo_Mate_backend.DTOs.HelpMe.Responses.HelpRequestResponseDto>(s => s.CompleteAsync(ht01Requester,
        new CompleteHelpRequestDto { RequestId = ht01Request, ExpectedVersion = request.Version, IdempotencyKey = completeKey }, default));
    Check(completed.Status == L.HelpRequestStatus.Completed && completed.Assignment!.Status == L.AssignmentStatus.Completed,
        "requester completes; assignment released");
    var replay = await Use<IHelpRequestService, Solo_Mate_backend.DTOs.HelpMe.Responses.HelpRequestResponseDto>(s => s.CompleteAsync(ht01Requester,
        new CompleteHelpRequestDto { RequestId = ht01Request, ExpectedVersion = request.Version, IdempotencyKey = completeKey }, default));
    Check(replay.Status == L.HelpRequestStatus.Completed, "completion retry with same key is idempotent");
    var again = await Code(() => Use<IHelpRequestService, object>(async s => await s.CompleteAsync(ht01Requester,
        new CompleteHelpRequestDto { RequestId = ht01Request, ExpectedVersion = completed.Version, IdempotencyKey = Key() }, default)));
    Check(again == "INVALID_STATE", "repeated completion with a new key rejected");
    Check(await OutboxCount("help.request.completed", ht01Request) == 1, "completion notification queued once");

    var tooMany = await Code(() => Use<IHelpFeedbackService, object>(async s => await s.SubmitAsync(ht01Requester,
        new SubmitHelpFeedbackRequestDto { RequestId = ht01Request, Stars = 6, IdempotencyKey = Key() }, default)));
    Check(tooMany == "VALIDATION_FAILED", "6 stars rejected");
    var longComment = await Code(() => Use<IHelpFeedbackService, object>(async s => await s.SubmitAsync(ht01Requester,
        new SubmitHelpFeedbackRequestDto { RequestId = ht01Request, Stars = 4, Comment = new string('x', 201), IdempotencyKey = Key() }, default)));
    Check(longComment == "VALIDATION_FAILED", "201-character comment rejected");
    var helperRates = await Code(() => Use<IHelpFeedbackService, object>(async s => await s.SubmitAsync(ht01Helper,
        new SubmitHelpFeedbackRequestDto { RequestId = ht01Request, Stars = 5, IdempotencyKey = Key() }, default)));
    Check(helperRates == "NOT_FOUND", "helper cannot rate");
    var rated = await Use<IHelpFeedbackService, Solo_Mate_backend.DTOs.HelpMe.Responses.HelpFeedbackResponseDto>(s => s.SubmitAsync(ht01Requester,
        new SubmitHelpFeedbackRequestDto { RequestId = ht01Request, Stars = 4, Comment = "Very kind, thank you.", IdempotencyKey = Key() }, default));
    Check(rated.Stars == 4, "requester rates completed help once");
    var twice = await Code(() => Use<IHelpFeedbackService, object>(async s => await s.SubmitAsync(ht01Requester,
        new SubmitHelpFeedbackRequestDto { RequestId = ht01Request, Stars = 5, IdempotencyKey = Key() }, default)));
    Check(twice == "FEEDBACK_ALREADY_SUBMITTED", "second feedback rejected");
}));

// ---------------- HT-06 cancellation ----------------
scenarios.Add(("HT-06 cancel closes offers and queues notifications", async () =>
{
    var c = Cluster(4);
    var requester = await seed.UserAsync("requester4");
    var helper = await seed.UserAsync("offered4", helping: true, skill: "DIRECTIONS", location: Near(c, 1));
    var created = await Use<IHelpRequestService, Solo_Mate_backend.DTOs.HelpMe.Responses.HelpRequestResponseDto>(s => s.CreateAsync(requester, NewRequest(c, Key()), default));
    var other = await Code(() => Use<IHelpRequestService, object>(async s => await s.CancelAsync(helper,
        new CancelHelpRequestDto { RequestId = created.RequestId, ExpectedVersion = created.Version, IdempotencyKey = Key() }, default)));
    Check(other == "NOT_FOUND", "only the requester can cancel");
    var cancelled = await Use<IHelpRequestService, Solo_Mate_backend.DTOs.HelpMe.Responses.HelpRequestResponseDto>(s => s.CancelAsync(requester,
        new CancelHelpRequestDto { RequestId = created.RequestId, Reason = "Found my way", ExpectedVersion = created.Version, IdempotencyKey = Key() }, default));
    Check(cancelled.Status == L.HelpRequestStatus.Cancelled, "request CANCELLED");
    var row = await seed.QueryAsync(db => db.HelpRequests.SingleAsync(r => r.Id == created.RequestId));
    Check(row.CancelledAt is not null && !row.IsLocationSharingActive, "cancellation timestamp set and location sharing stopped");
    Check(await seed.QueryAsync(db => db.HelpOffers.AllAsync(o => o.HelpRequestId != created.RequestId || o.Status == HelpOfferStatus.Withdrawn)),
        "pending offers withdrawn");
    Check(await seed.QueryAsync(db => db.HelpStatusHistories.AnyAsync(h => h.HelpRequestId == created.RequestId && h.Reason == "Found my way")),
        "cancellation reason recorded in history");
    Check(await OutboxCount("help.request.cancelled", created.RequestId) == 1, "offered helper notification queued (not delivered)");
    var twice = await Code(() => Use<IHelpRequestService, object>(async s => await s.CancelAsync(requester,
        new CancelHelpRequestDto { RequestId = created.RequestId, ExpectedVersion = cancelled.Version, IdempotencyKey = Key() }, default)));
    Check(twice == "INVALID_STATE", "terminal request cannot be cancelled again");
    var anew = await Use<IHelpRequestService, Guid>(async s => (await s.CreateAsync(requester, NewRequest(c, Key()), default)).RequestId);
    Check(anew != created.RequestId, "Request Again creates a new request id");
}));

// ---------------- Helper withdrawal after assignment ----------------
scenarios.Add(("helper withdrawal during assistance", async () =>
{
    var c = Cluster(5);
    var requester = await seed.UserAsync("requester5");
    var helper = await seed.UserAsync("helper5", helping: true, skill: "DIRECTIONS", location: Near(c, 1));
    var request = await Use<IHelpRequestService, Guid>(async s => (await s.CreateAsync(requester, NewRequest(c, Key()), default)).RequestId);
    var offer = await seed.QueryAsync(db => db.HelpOffers.SingleAsync(o => o.HelpRequestId == request));
    await Use<IHelpOfferService, object>(async s => await s.RespondAsync(helper, new RespondToHelpOfferRequestDto
        { OfferId = offer.Id, Accept = true, ExpectedVersion = Convert.ToBase64String(offer.RowVersion), IdempotencyKey = Key() }, default));
    var assignment = (await Use<IHelpRequestService, Solo_Mate_backend.DTOs.HelpMe.Responses.HelpRequestResponseDto>(s => s.GetAsync(requester, request, default))).Assignment!;
    var asRequester = await Use<IHelpCancellationService, Solo_Mate_backend.Services.HelpMe.Transactions.HelpTransactionResult<Solo_Mate_backend.Services.HelpMe.Cancellation.HelpCancellationDecision>>(s =>
        s.WithdrawAssignmentAsync(requester, new WithdrawHelpAssignmentRequestDto { AssignmentId = assignment.AssignmentId, ExpectedVersion = assignment.Version, IdempotencyKey = Key() }, default));
    Check(!asRequester.ShouldCommit && asRequester.FailureCode == "NOT_FOUND", "requester cannot withdraw as helper");
    var result = await Use<IHelpCancellationService, Solo_Mate_backend.Services.HelpMe.Transactions.HelpTransactionResult<Solo_Mate_backend.Services.HelpMe.Cancellation.HelpCancellationDecision>>(s =>
        s.WithdrawAssignmentAsync(helper, new WithdrawHelpAssignmentRequestDto { AssignmentId = assignment.AssignmentId, Reason = "Vehicle problem", ExpectedVersion = assignment.Version, IdempotencyKey = Key() }, default));
    Check(result.ShouldCommit, $"helper withdrawal committed ({result.FailureCode})");
    var rows = await seed.QueryAsync(async db => (await db.HelpRequests.SingleAsync(r => r.Id == request)).Status == HelpRequestStatus.Searching &&
        (await db.HelpAssignments.SingleAsync(a => a.Id == assignment.AssignmentId)).Status == AssignmentStatus.Cancelled);
    Check(rows, "assignment CANCELLED and request back to SEARCHING");
    Check(await OutboxCount("help.request.cancelled", request) == 0, "no false cancelled notification for the requester");
    Check(await seed.QueryAsync(db => db.HelpOffers.AllAsync(o => o.HelpRequestId != request || o.Status != HelpOfferStatus.Pending)),
        "withdrawing helper gets no new pending offer");

    // Another helper who becomes available afterwards is offered the request and can take it over.
    var second = await seed.UserAsync("helper5b", helping: true, skill: "DIRECTIONS", location: Near(c, 1));
    clock.Advance(TimeSpan.FromSeconds(2));
    await Use<IHelpMatchingCoordinator, bool>(async s => { await s.AdvanceAsync(request, default); return true; });
    var secondOffer = await seed.QueryAsync(db => db.HelpOffers.SingleOrDefaultAsync(o =>
        o.HelpRequestId == request && o.HelperUserId == second && o.Status == HelpOfferStatus.Pending));
    Check(secondOffer is not null, "a helper who became available after the withdrawal is offered the request");
    Check(!await seed.QueryAsync(db => db.HelpOffers.AnyAsync(o => o.HelpRequestId == request && o.HelperUserId == helper && o.Status == HelpOfferStatus.Pending)),
        "the helper who withdrew is not offered the request again");
    await Use<IHelpOfferService, object>(async s => await s.RespondAsync(second, new RespondToHelpOfferRequestDto
        { OfferId = secondOffer!.Id, Accept = true, ExpectedVersion = Convert.ToBase64String(secondOffer.RowVersion), IdempotencyKey = Key() }, default));
    var reassigned = await seed.QueryAsync(async db =>
        (await db.HelpRequests.SingleAsync(r => r.Id == request)).Status == HelpRequestStatus.Accepted &&
        await db.HelpAssignments.CountAsync(a => a.HelpRequestId == request) == 2 &&
        await db.HelpAssignments.CountAsync(a => a.HelpRequestId == request && a.Status == AssignmentStatus.Cancelled) == 1 &&
        await db.HelpAssignments.CountAsync(a => a.HelpRequestId == request && a.Status == AssignmentStatus.Assigned && a.HelperUserId == second) == 1);
    Check(reassigned, "request is Accepted again: one cancelled and one live assignment on the same request");
    var visible = await Use<IHelpRequestService, Solo_Mate_backend.DTOs.HelpMe.Responses.HelpRequestResponseDto>(s => s.GetAsync(requester, request, default));
    Check(visible.Assignment is not null && visible.Assignment.Status != L.AssignmentStatus.Cancelled,
        "the requester sees the new live assignment, not the cancelled one");
}));

// ---------------- HT-11 / HT-14 helping mode and availability ----------------
scenarios.Add(("HT-11/HT-14 helping mode and availability", async () =>
{
    var c = Cluster(6);
    var helper = await seed.UserAsync("helper6", helping: true, skill: "DIRECTIONS", location: Near(c, 1));
    var requester = await seed.UserAsync("requester6");
    var request = await Use<IHelpRequestService, Guid>(async s => (await s.CreateAsync(requester, NewRequest(c, Key()), default)).RequestId);
    var pendingBefore = await Use<IHelpOfferService, int>(async s => (await s.GetMyPendingOffersAsync(helper, default)).Count);
    Check(pendingBefore == 1, "helper inbox shows the pending offer");

    var mode = await Use<IHelpingModeService, Solo_Mate_backend.DTOs.HelpMe.Responses.HelpingModeResponseDto>(s => s.GetAsync(helper, default));
    var stale = await Code(() => Use<IHelpingModeService, object>(async s => await s.UpdateAsync(helper,
        new UpdateHelpingModeRequestDto { Enabled = false, ExpectedVersion = "AAAAAAAAAAE=", IdempotencyKey = Key() }, default)));
    Check(stale == "VERSION_CONFLICT", "stale helping-mode version rejected");
    var off = await Use<IHelpingModeService, Solo_Mate_backend.DTOs.HelpMe.Responses.HelpingModeResponseDto>(s => s.UpdateAsync(helper,
        new UpdateHelpingModeRequestDto { Enabled = false, ExpectedVersion = mode.Version, IdempotencyKey = Key() }, default));
    Check(!off.Enabled, "Helping Mode OFF persisted");
    Check(await Use<IHelpOfferService, int>(async s => (await s.GetMyPendingOffersAsync(helper, default)).Count) == 0 &&
          await seed.QueryAsync(db => db.HelpOffers.AnyAsync(o => o.HelpRequestId == request && o.Status == HelpOfferStatus.Withdrawn)),
        "turning OFF withdraws pending offers");
    var availability = await seed.QueryAsync(db => db.HelperAvailabilities.SingleAsync(a => a.HelperUserId == helper));
    var whileOff = await Code(() => Use<IHelpingModeService, object>(async s => await s.UpdateAvailabilityAsync(helper,
        new UpdateHelperAvailabilityRequestDto { IsAvailable = true, Latitude = c.Item1, Longitude = c.Item2,
            LocationCapturedAt = clock.GetUtcNow(), LocationSharingConsent = true,
            ExpectedVersion = Convert.ToBase64String(availability.RowVersion), IdempotencyKey = Key() }, default)));
    Check(whileOff == "HELPING_MODE_DISABLED", "cannot become available while Helping Mode is OFF");
    var noPreference = await seed.UserAsync("noprefs", preference: false);
    var missing = await Code(() => Use<IHelpingModeService, object>(async s => await s.UpdateAsync(noPreference,
        new UpdateHelpingModeRequestDto { Enabled = true, ExpectedVersion = "AAAAAAAAAAA=", IdempotencyKey = Key() }, default)));
    Check(missing == "PREFERENCES_NOT_INITIALIZED", "helping mode requires initialized profile preferences");

    var on = await Use<IHelpingModeService, Solo_Mate_backend.DTOs.HelpMe.Responses.HelpingModeResponseDto>(s => s.UpdateAsync(helper,
        new UpdateHelpingModeRequestDto { Enabled = true, ExpectedVersion = off.Version, IdempotencyKey = Key() }, default));
    var heartbeat = await Use<IHelpingModeService, Solo_Mate_backend.DTOs.HelpMe.Responses.HelperAvailabilityResponseDto>(s => s.UpdateAvailabilityAsync(helper,
        new UpdateHelperAvailabilityRequestDto { IsAvailable = true, Latitude = c.Item1 + 0.005, Longitude = c.Item2,
            LocationCapturedAt = clock.GetUtcNow(), LocationSharingConsent = true,
            ExpectedVersion = Convert.ToBase64String(availability.RowVersion), IdempotencyKey = Key() }, default));
    Check(on.Enabled && heartbeat.IsAvailable && heartbeat.HasUsableLocation, "ON + consented heartbeat makes helper available");

    var skills = await Use<IHelperSkillService, Solo_Mate_backend.DTOs.HelpMe.HelperSkillsResponseDto>(s => s.ReplaceAsync(helper,
        new UpdateHelperSkillsRequestDto { CategoryCodes = new[] { "TRANSPORT", "DIRECTIONS" }, IdempotencyKey = Key() }, default));
    Check(skills.CategoryCodes.SequenceEqual(new[] { "DIRECTIONS", "TRANSPORT" }), "helper skills replaced");
    var badSkill = await Code(() => Use<IHelperSkillService, object>(async s => await s.ReplaceAsync(helper,
        new UpdateHelperSkillsRequestDto { CategoryCodes = new[] { "SURGERY" }, IdempotencyKey = Key() }, default)));
    Check(badSkill == "VALIDATION_FAILED", "unapproved skill rejected");
}));

// ---------------- HT-04 rounds, unfulfilled and expiry ----------------
scenarios.Add(("HT-04 radius rounds, UNFULFILLED and EXPIRED", async () =>
{
    var c = Cluster(7);
    var requester = await seed.UserAsync("requester7");
    var far = await seed.UserAsync("far7", helping: true, skill: "LANGUAGE", location: Near(c, 8));
    var request = await Use<IHelpRequestService, Guid>(async s => (await s.CreateAsync(requester, NewRequest(c, Key(), category: "LANGUAGE"), default)).RequestId);
    var row = await seed.QueryAsync(db => db.HelpRequests.SingleAsync(r => r.Id == request));
    Check(row.MatchingRound == 1 && row.Status == HelpRequestStatus.Searching, "round 1 (2 km) found nobody; still SEARCHING");
    clock.Advance(TimeSpan.FromSeconds(2));
    await Use<IHelpMatchingCoordinator, bool>(async s => { await s.AdvanceAsync(request, default); return true; });
    clock.Advance(TimeSpan.FromSeconds(2));
    await Use<IHelpMatchingCoordinator, bool>(async s => { await s.AdvanceAsync(request, default); return true; });
    row = await seed.QueryAsync(db => db.HelpRequests.SingleAsync(r => r.Id == request));
    var offer = await seed.QueryAsync(db => db.HelpOffers.SingleOrDefaultAsync(o => o.HelpRequestId == request));
    Check(row.MatchingRound == 3 && offer?.HelperUserId == far && offer.MatchingRound == 3,
        "round 3 (10 km) reached the far helper");
    clock.Advance(TimeSpan.FromSeconds(61));
    await Use<IHelpMatchingCoordinator, bool>(async s => { await s.AdvanceAsync(request, default); return true; });
    row = await seed.QueryAsync(db => db.HelpRequests.SingleAsync(r => r.Id == request));
    offer = await seed.QueryAsync(db => db.HelpOffers.SingleAsync(o => o.HelpRequestId == request));
    Check(offer.Status == HelpOfferStatus.Expired && row.Status == HelpRequestStatus.Unfulfilled,
        "unanswered final round -> offer EXPIRED, request UNFULFILLED");
    var lateAccept = await Code(() => Use<IHelpOfferService, object>(async s => await s.RespondAsync(far,
        new RespondToHelpOfferRequestDto { OfferId = offer.Id, Accept = true, ExpectedVersion = Convert.ToBase64String(offer.RowVersion), IdempotencyKey = Key() }, default)));
    Check(lateAccept is "INVALID_STATE" or "OFFER_EXPIRED", "expired offer cannot be accepted");

    var c2 = Cluster(8);
    var requester2 = await seed.UserAsync("requester8");
    await seed.UserAsync("near8", helping: true, skill: "DIRECTIONS", location: Near(c2, 1), push: false);
    var request2 = await Use<IHelpRequestService, Guid>(async s => (await s.CreateAsync(requester2, NewRequest(c2, Key()), default)).RequestId);
    clock.Advance(TimeSpan.FromMinutes(5));
    await Use<IHelpMatchingCoordinator, bool>(async s => { await s.AdvanceAsync(request2, default); return true; });
    var expired = await seed.QueryAsync(db => db.HelpRequests.SingleAsync(r => r.Id == request2));
    Check(expired.Status == HelpRequestStatus.Expired && !expired.IsLocationSharingActive,
        "matching deadline -> request EXPIRED and location sharing stopped");
    var worker = await HelpMeMatchingWorker.RunOnceAsync(services.GetRequiredService<IServiceScopeFactory>(), default);
    Check(worker >= 0, "matching worker cycle runs without error");
}));

// ---------------- Emergency directory ----------------
scenarios.Add(("emergency directory fails closed", async () =>
{
    var code = await Code(() => Use<IHelpEmergencyDirectoryService, object>(async s => await s.GetVerifiedContactsAsync("LK", default)));
    Check(code == "EMERGENCY_DIRECTORY_UNAVAILABLE", "no unverified numbers are served (503)");
    var invalid = await Code(() => Use<IHelpEmergencyDirectoryService, object>(async s => await s.GetVerifiedContactsAsync("LKA", default)));
    Check(invalid == "VALIDATION_FAILED", "invalid country code rejected");
}));

// ---------------- HTTP ----------------
scenarios.Add(("HTTP host: auth, roles, routes, Swagger", () => HttpSuite.RunAsync(connection, clock, seed, Check)));

foreach (var (name, run) in scenarios)
{
    try { await run(); }
    catch (Exception e) { failures.Add(name); Console.WriteLine($"FAIL [{name}] {e.GetType().Name}: {e.Message}"); }
}

Console.WriteLine($"HelpMe SQL results: {passed} checks passed; {failures.Count} scenario(s) failed of {scenarios.Count}");
Console.WriteLine("Database: isolated LocalDB catalogue created for this run | External providers: NONE | Tokens printed: NO");
return failures.Count == 0 ? 0 : 1;
