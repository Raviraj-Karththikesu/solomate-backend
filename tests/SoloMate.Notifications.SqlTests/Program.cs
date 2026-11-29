using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Solo_Mate_backend.BackgroundServices;
using Solo_Mate_backend.DTOs.HelpMe.Requests;
using Solo_Mate_backend.DTOs.Notifications;
using Solo_Mate_backend.Exceptions;
using Solo_Mate_backend.Interfaces.Repositories.Notifications;
using Solo_Mate_backend.Interfaces.Services.HelpMe;
using Solo_Mate_backend.Interfaces.Services.Notifications;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Services.Notifications.Application;
using Solo_Mate_backend.Services.Notifications.Security;
using SoloMate.Notifications.SqlTests;
using L = Solo_Mate_backend.Services.HelpMe.Lifecycle;

// Notifications module tests (Task 07 sections 07-09, 15-17) on a fresh isolated LocalDB
// catalogue. Events come from the real HelpMe producer; push uses a scripted fake transport.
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
var sender = new FakePushSender();
await using var services = Fixture.Build(connection, clock, sender);
var seed = new Seeder(services, clock);

async Task<R> Use<T, R>(Func<T, Task<R>> call) where T : notnull
{
    await using var scope = services.CreateAsyncScope();
    return await call(scope.ServiceProvider.GetRequiredService<T>());
}
async Task Run<T>(Func<T, Task> call) where T : notnull
{
    await using var scope = services.CreateAsyncScope();
    await call(scope.ServiceProvider.GetRequiredService<T>());
}
async Task<string> Fails(Func<Task> call)
{
    try { await call(); return "NONE"; }
    catch (Exception e) { return e.GetType().Name; }
}
Task<int> ProcessEvents() => Use<INotificationEventService, int>(s => s.ProcessDueEventsAsync(100));
Task<int> ProcessAttempts() => Use<INotificationDeliveryService, int>(s => s.ProcessDueAttemptsAsync(100));
var k = 0;
string Key() => $"notify-key-{++k}-{Guid.NewGuid():N}";
(double, double) Spot(int n) => (6.0 + n * 0.6, 80.5);

async Task<Guid> RequestHelp(TestUser requester, (double Lat, double Lon) at) =>
    await Use<IHelpRequestService, Guid>(async s => (await s.CreateAsync(requester.Id, new CreateHelpRequestDto
    {
        CategoryCode = "DIRECTIONS", Urgency = "NORMAL", Details = "Need directions to the station please.",
        Latitude = at.Lat, Longitude = at.Lon, LocationCapturedAt = clock.GetUtcNow().AddSeconds(-2),
        LocationSharingConsent = true, IdempotencyKey = Key()
    }, default)).RequestId);

async Task<Guid> Accept(TestUser helper, Guid requestId)
{
    var offer = await seed.QueryAsync(db => db.HelpOffers.SingleAsync(o => o.HelpRequestId == requestId && o.HelperUserId == helper.Id));
    await Use<IHelpOfferService, object>(async s => await s.RespondAsync(helper.Id, new RespondToHelpOfferRequestDto
    {
        OfferId = offer.Id, Accept = true, ExpectedVersion = Convert.ToBase64String(offer.RowVersion), IdempotencyKey = Key()
    }, default));
    return offer.Id;
}

Task<DeviceRegistrationResponse> Register(TestUser user, string installation, string token) =>
    Use<IDeviceRegistrationService, DeviceRegistrationResponse>(s => s.RegisterAsync(user.Id, user.Session, installation,
        new DeviceRegistrationRequest { Token = token, Platform = "android" }));

var scenarios = new List<(string, Func<Task>)>();

scenarios.Add(("registration fails closed", async () =>
{
    foreach (var (label, overrides) in new (string, Dictionary<string, string?>)[]
    {
        ("no JWT runtime", new() { ["Jwt:Enabled"] = "false" }),
        ("worker without approved cadence", new() { ["Notifications:Worker:Enabled"] = "true" })
    })
    {
        try { await using var _ = Fixture.Build(connection, clock, null, overrides); Check(false, "accepted " + label); }
        catch (InvalidOperationException e) when (!e.Message.StartsWith("accepted")) { Check(true, "registration rejected: " + label); }
    }
    await using var unconfigured = Fixture.Build(connection, clock, null);
    await using var scope = unconfigured.CreateAsyncScope();
    Check(!scope.ServiceProvider.GetRequiredService<IPushNotificationSender>().IsConfigured, "default push transport is unconfigured (no sends)");
}));

// ---------- outbox -> inbox ----------
TestUser offerHelper = null!, requester1 = null!;
Guid request1 = Guid.Empty;
scenarios.Add(("event processing: inbox rows, attempts and suppression", async () =>
{
    var at = Spot(1);
    requester1 = await seed.UserAsync("requester1");
    offerHelper = await seed.UserAsync("helper-device", helping: true, location: (at.Item1 + 0.005, at.Item2));
    var noDevice = await seed.UserAsync("helper-nodevice", helping: true, location: (at.Item1 + 0.006, at.Item2));
    var pushOff = await seed.UserAsync("helper-pushoff", helping: true, location: (at.Item1 + 0.007, at.Item2), pushPreference: false);
    await Register(offerHelper, "install-helper-1", "synthetic-token-helper-1");
    await Register(requester1, "install-requester-1", "synthetic-token-requester-1");

    request1 = await RequestHelp(requester1, at);
    var outboxCount = await seed.QueryAsync(db => db.OutboxEvents.CountAsync(e => e.AggregateId == request1));
    Check(outboxCount == 3, "HelpMe staged request.available + one offer.created per push-consented helper");
    var processed = await ProcessEvents();
    var states = await seed.QueryAsync(db => db.OutboxEvents.Where(e => e.AggregateId == request1)
        .Select(e => e.EventType + ":" + e.ProcessingStatus + ":" + (e.FailureCode ?? "-")).ToListAsync());
    Check(processed >= 3, $"worker processed the due events ({processed}; {string.Join(", ", states)})");
    Check(await seed.QueryAsync(db => db.OutboxEvents.Where(e => e.AggregateId == request1).AllAsync(e => e.ProcessingStatus == "Processed" && e.ProcessedAt != null)),
        "events marked Processed with ProcessedAt");

    var rows = await seed.QueryAsync(db => db.Notifications.Where(n => db.OutboxEvents.Any(e => e.EventId == n.EventId && e.AggregateId == request1)).ToListAsync());
    Check(rows.Count == 2 && rows.All(n => n.Category == "help_me" && n.TargetType == "HelpOffer"),
        "one inbox row per offered helper; internal request.available creates none");
    Check(rows.All(n => !n.Summary.Contains("station")), "summary is generic (no assistance description)");
    var logs = await seed.QueryAsync(db => db.DeliveryLogs.Where(l => rows.Select(r => r.NotificationId).Contains(l.NotificationId)).ToListAsync());
    Check(logs.Count(l => l.RecipientUserId == offerHelper.Id && l.Status == "Pending" && l.AttemptNo == 1 && l.DeviceTokenId != null) == 1,
        "active device gets one Pending attempt 1");
    Check(logs.Single(l => l.RecipientUserId == noDevice.Id).ErrorCode == "NO_ACTIVE_DEVICE", "no device -> Suppressed NO_ACTIVE_DEVICE");
    Check(!rows.Any(n => n.RecipientUserId == pushOff.Id), "push-disabled helper received no offer event from the producer");

    // Replay after a crash: put an event back to Pending; uniqueness prevents a duplicate inbox row.
    var offerEvent = await seed.QueryAsync(db => db.OutboxEvents.FirstAsync(e => e.AggregateId == request1 && e.EventType == "help.offer.created"));
    await seed.QueryAsync(db => db.OutboxEvents.Where(e => e.EventId == offerEvent.EventId).ExecuteUpdateAsync(s => s
        .SetProperty(e => e.ProcessingStatus, "Pending").SetProperty(e => e.ProcessedAt, (DateTimeOffset?)null)
        .SetProperty(e => e.NextAttemptAt, clock.GetUtcNow())));
    await ProcessEvents();
    Check(await seed.QueryAsync(db => db.Notifications.CountAsync(n => n.EventId == offerEvent.EventId)) == 1, "replayed event creates no duplicate inbox row");
}));

scenarios.Add(("quarantine and processing retry", async () =>
{
    var user = await seed.UserAsync("quarantine-target");
    var actorUser = await seed.UserAsync("quarantine-actor");
    var now = clock.GetUtcNow();
    Guid Stage(string type, string aggregateType, int schema = 1, string data = "{}")
    {
        var id = Guid.NewGuid();
        seed.QueryAsync(async db =>
        {
            db.OutboxEvents.Add(new OutboxEvent
            {
                EventId = id, SchemaVersion = schema, EventType = type, AggregateType = aggregateType, AggregateId = Guid.NewGuid(),
                ActorUserId = actorUser.Id, RecipientUserIdsJson = $"[\"{user.Id}\"]", DataJson = data, OccurredAt = now,
                ExpiresAt = now.AddHours(1), ProcessingStatus = "Pending", NextAttemptAt = now, CreatedAt = now, UpdatedAt = now
            });
            return await db.SaveChangesAsync();
        }).GetAwaiter().GetResult();
        return id;
    }
    var unknownType = Stage("marketing.blast", "Campaign");
    var badSchema = Stage("help.request.cancelled", "HelpRequest", schema: 2, data: "{\"requestId\":\"" + Guid.NewGuid() + "\"}");
    var forged = Stage("help.request.cancelled", "HelpRequest", data: "{\"requestId\":\"" + Guid.NewGuid() + "\"}");
    await ProcessEvents();
    foreach (var (id, label) in new[] { (unknownType, "unknown event type"), (badSchema, "unsupported schema"), (forged, "forged relationship") })
    {
        var row = await seed.QueryAsync(db => db.OutboxEvents.SingleAsync(e => e.EventId == id));
        Check(row.ProcessingStatus == "Quarantined" && row.FailureCode is not null, $"{label} quarantined with sanitized code ({row.FailureCode})");
    }
    Check(await seed.QueryAsync(db => db.Notifications.CountAsync(n => n.RecipientUserId == user.Id)) == 0, "quarantined events create no notifications");

    // Processing failures back off 30/60/120 s, then quarantine.
    var retryId = Stage("help.request.cancelled", "HelpRequest", data: "{\"requestId\":\"" + Guid.NewGuid() + "\"}");
    var failuresRecorded = 0;
    for (var round = 0; round < 8 && failuresRecorded < 4; round++)
    {
        var claimed = await Use<INotificationOutboxRepository, IReadOnlyList<NotificationEventDto>>(r =>
            r.ClaimDueEventsAsync(Guid.NewGuid(), clock.GetUtcNow().UtcDateTime, clock.GetUtcNow().UtcDateTime.AddSeconds(120), 500));
        if (claimed.Any(e => e.EventId == retryId))
        {
            var owner = await seed.QueryAsync(db => db.OutboxEvents.Where(e => e.EventId == retryId).Select(e => e.LeaseOwner!.Value).SingleAsync());
            if (await Use<INotificationOutboxRepository, bool>(r => r.RecordProcessingFailureAsync(retryId, owner, "TRANSIENT_TEST",
                    clock.GetUtcNow().UtcDateTime)))
                failuresRecorded++;
        }
        clock.Advance(TimeSpan.FromSeconds(121));
    }
    var retried = await seed.QueryAsync(db => db.OutboxEvents.SingleAsync(e => e.EventId == retryId));
    Check(retried.ProcessingStatus == "Quarantined" && retried.RetryCount == 3 && retried.FailureCode == "PROCESSING_RETRY_EXHAUSTED",
        $"processing failures retry 3 times then quarantine ({retried.ProcessingStatus}, {retried.RetryCount}, {retried.FailureCode}, recorded={failuresRecorded})");
}));

// ---------- inbox API ----------
scenarios.Add(("inbox paging, read state and read-all boundary", async () =>
{
    var helper = offerHelper;
    var page = await Use<INotificationService, NotificationPage>(s => s.GetNotificationsAsync(helper.Id, helper.Session, new NotificationQuery()));
    Check(page.Items.Count == 1 && page.UnreadCount == 1 && page.ReadAllBoundary is not null, "inbox returns owned item, unread count and boundary");

    // Two more notifications for the same helper via new HelpMe requests. Earlier scenarios advanced
    // the clock, so refresh the helper's heartbeat (availability freshness is 90 s).
    await seed.QueryAsync(db => db.HelperAvailabilities.Where(a => a.HelperUserId == helper.Id).ExecuteUpdateAsync(s => s
        .SetProperty(a => a.LastHeartbeatAt, clock.GetUtcNow()).SetProperty(a => a.LastAvailabilityAt, clock.GetUtcNow())
        .SetProperty(a => a.LocationCapturedAt, clock.GetUtcNow()).SetProperty(a => a.UpdatedAt, clock.GetUtcNow())));
    for (var i = 2; i <= 3; i++)
    {
        var requester = await seed.UserAsync("pager" + i);
        var at = Spot(1);
        await RequestHelp(requester, at);
        clock.Advance(TimeSpan.FromSeconds(1));
    }
    await ProcessEvents();
    var first = await Use<INotificationService, NotificationPage>(s => s.GetNotificationsAsync(helper.Id, helper.Session, new NotificationQuery { Limit = 2 }));
    var second = await Use<INotificationService, NotificationPage>(s => s.GetNotificationsAsync(helper.Id, helper.Session,
        new NotificationQuery { Limit = 2, Cursor = first.NextCursor }));
    Check(first.Items.Count == 2 && first.NextCursor is not null && second.Items.Count == 1 && second.NextCursor is null,
        "stable cursor paging (2 + 1)");
    Check(first.Items[0].CreatedAt > first.Items[1].CreatedAt && first.Items[1].CreatedAt > second.Items[0].CreatedAt, "newest first");
    var stranger = await seed.UserAsync("stranger");
    Check(await Fails(() => Use<INotificationService, NotificationPage>(s => s.GetNotificationsAsync(stranger.Id, stranger.Session,
        new NotificationQuery { Limit = 2, Cursor = first.NextCursor }))) == nameof(ValidationException), "cursor is bound to its account");
    Check(await Fails(() => Use<INotificationService, NotificationPage>(s => s.GetNotificationsAsync(helper.Id, helper.Session,
        new NotificationQuery { Filter = "unread", Limit = 2, Cursor = first.NextCursor }))) == nameof(ValidationException), "cursor is bound to its filter");

    var target = first.Items[1].Id;
    await Run<INotificationService>(s => s.MarkReadAsync(helper.Id, helper.Session, target));
    var readAt = await seed.QueryAsync(db => db.Notifications.Where(n => n.NotificationId == target).Select(n => n.ReadAt).SingleAsync());
    clock.Advance(TimeSpan.FromSeconds(5));
    await Run<INotificationService>(s => s.MarkReadAsync(helper.Id, helper.Session, target));
    Check(readAt is not null && await seed.QueryAsync(db => db.Notifications.Where(n => n.NotificationId == target).Select(n => n.ReadAt).SingleAsync()) == readAt,
        "mark-read is idempotent and preserves the original ReadAt");
    Check(await Fails(() => Run<INotificationService>(s => s.MarkReadAsync(stranger.Id, stranger.Session, target))) == nameof(NotFoundException),
        "foreign notification -> 404 with no mutation");

    var snapshot = await Use<INotificationService, NotificationPage>(s => s.GetNotificationsAsync(helper.Id, helper.Session, new NotificationQuery { Filter = "unread", Limit = 1 }));
    var later = await seed.UserAsync("late-arrival");
    await RequestHelp(later, Spot(1));
    await ProcessEvents();
    await Run<INotificationService>(s => s.MarkAllReadAsync(helper.Id, helper.Session, new ReadAllRequest { ReadAllBoundary = snapshot.ReadAllBoundary! }));
    var after = await Use<INotificationService, NotificationPage>(s => s.GetNotificationsAsync(helper.Id, helper.Session, new NotificationQuery()));
    Check(after.UnreadCount == 1 && after.Items[0].ReadAt is null && after.Items.Skip(1).All(i => i.ReadAt is not null),
        "read-all marks only records at/before the boundary; later arrivals stay unread");
    Check(await Fails(() => Run<INotificationService>(s => s.MarkAllReadAsync(stranger.Id, stranger.Session,
        new ReadAllRequest { ReadAllBoundary = snapshot.ReadAllBoundary! }))) == nameof(NotFoundException), "another account's boundary -> 404");
    clock.Advance(TimeSpan.FromDays(7));
    Check(await Fails(() => Run<INotificationService>(s => s.MarkAllReadAsync(helper.Id, helper.Session,
        new ReadAllRequest { ReadAllBoundary = after.ReadAllBoundary! }))) == nameof(NotificationBoundaryExpiredException),
        "expired boundary -> 409 BOUNDARY_EXPIRED");
}));

scenarios.Add(("target resolution and preferences", async () =>
{
    var helper = offerHelper;
    var all = await Use<INotificationService, NotificationPage>(s => s.GetNotificationsAsync(helper.Id, helper.Session, new NotificationQuery { Limit = 50 }));
    var resolved = await Use<INotificationService, TargetResolutionDto>(s => s.ResolveTargetAsync(helper.Id, helper.Session, all.Items[^1].Id));
    Check(!resolved.Available && resolved.TargetId is null, "expired offer target resolves as unavailable (no identifiers leaked)");
    var stranger = await seed.UserAsync("target-stranger");
    Check(await Fails(() => Use<INotificationService, TargetResolutionDto>(s => s.ResolveTargetAsync(stranger.Id, stranger.Session, all.Items[0].Id))) ==
        nameof(NotFoundException), "foreign target resolution -> 404");

    var fresh = await seed.UserAsync("prefs", preferenceRow: false);
    var initial = await Use<INotificationPreferenceService, NotificationPreferenceDto>(s => s.GetPreferencesAsync(fresh.Id, fresh.Session));
    Check(initial.Version == 0 && !initial.PushEnabled, "unsaved preferences report the effective state (push off, Version 0)");
    var saved = await Use<INotificationPreferenceService, NotificationPreferenceDto>(s => s.UpdatePreferencesAsync(fresh.Id, fresh.Session,
        new UpdateNotificationPreferenceRequest { PushEnabled = true, ConnectMePush = true, ChatPush = false, HelpMePush = true, Version = 0 }));
    Check(saved.Version == 1 && saved.PushEnabled && !saved.ChatPush, "first save creates Version 1");
    Check(await Fails(() => Use<INotificationPreferenceService, NotificationPreferenceDto>(s => s.UpdatePreferencesAsync(fresh.Id, fresh.Session,
        new UpdateNotificationPreferenceRequest { PushEnabled = false, ConnectMePush = true, ChatPush = true, HelpMePush = true, Version = 0 }))) ==
        nameof(NotificationConflictException), "stale version -> 409");
    var next = await Use<INotificationPreferenceService, NotificationPreferenceDto>(s => s.UpdatePreferencesAsync(fresh.Id, fresh.Session,
        new UpdateNotificationPreferenceRequest { PushEnabled = false, ConnectMePush = true, ChatPush = false, HelpMePush = true, Version = 1 }));
    Check(next.Version == 2 && !next.PushEnabled && next.HelpMePush, "master switch OFF preserves category settings");
}));

scenarios.Add(("device registration", async () =>
{
    var a = await seed.UserAsync("device-a");
    var b = await seed.UserAsync("device-b");
    var first = await Register(a, "install-shared", "synthetic-token-shared");
    var row = await seed.QueryAsync(db => db.DeviceTokens.SingleAsync(t => t.DeviceTokenId == first.DeviceTokenId));
    Check(first.Active && row.ProtectedToken.Length > 0 &&
          !System.Text.Encoding.UTF8.GetString(row.ProtectedToken).Contains("synthetic-token-shared") && row.TokenHash.Length == 32,
        "token stored encrypted with a 32-byte hash, never plaintext");
    await Register(b, "install-shared", "synthetic-token-shared-b");
    var rebound = await seed.QueryAsync(db => db.DeviceTokens.SingleAsync(t => t.InstallationId == "install-shared"));
    Check(rebound.UserId == b.Id && rebound.RegistrationGeneration != row.RegistrationGeneration,
        "new login rebinds the installation with a new generation (no inherited registration)");
    await Run<IDeviceRegistrationService>(s => s.DeactivateAsync(a.Id, a.Session, "install-shared"));
    Check(await seed.QueryAsync(db => db.DeviceTokens.AnyAsync(t => t.InstallationId == "install-shared" && t.IsActive)),
        "another account cannot deactivate the installation");
    await Run<IDeviceRegistrationService>(s => s.DeactivateAsync(b.Id, b.Session, "install-shared"));
    await Run<IDeviceRegistrationService>(s => s.DeactivateAsync(b.Id, b.Session, "install-shared"));
    Check(!await seed.QueryAsync(db => db.DeviceTokens.AnyAsync(t => t.InstallationId == "install-shared" && t.IsActive)), "deactivate is idempotent");
    await Register(a, "install-a1", "synthetic-token-moving");
    await Register(a, "install-a2", "synthetic-token-moving");
    Check(!await seed.QueryAsync(db => db.DeviceTokens.Where(t => t.InstallationId == "install-a1").Select(t => t.IsActive).SingleAsync()),
        "token moved to a new installation supersedes the old registration");
    Check(await Fails(() => Use<IDeviceRegistrationService, DeviceRegistrationResponse>(s => s.RegisterAsync(a.Id, a.Session, "install-ios",
        new DeviceRegistrationRequest { Token = "synthetic", Platform = "ios" }))) == nameof(ValidationException), "non-android platform rejected");
    Check(await Fails(() => Use<IDeviceRegistrationService, DeviceRegistrationResponse>(s => s.RegisterAsync(a.Id, Guid.NewGuid(), "install-x",
        new DeviceRegistrationRequest { Token = "synthetic-x", Platform = "android" }))) == nameof(UnauthorizedAccessException),
        "registration requires the caller's active session");
    await Run<IDeviceRegistrationService>(s => s.RevokeSessionAsync(a.Id, a.Session));
    Check(!await seed.QueryAsync(db => db.DeviceTokens.AnyAsync(t => t.UserId == a.Id && t.IsActive)), "sign-out revokes the session's registrations");
}));

// ---------- delivery ----------
scenarios.Add(("delivery: accept, retry chain, invalid token, suppression, recovery", async () =>
{
    var at = Spot(2);
    var requester = await seed.UserAsync("delivery-requester");
    var helper = await seed.UserAsync("delivery-helper", helping: true, location: (at.Item1 + 0.004, at.Item2));
    await Register(requester, "install-delivery-requester", "synthetic-token-requester-d");
    await Register(helper, "install-delivery-helper", "synthetic-token-helper-d");
    var request = await RequestHelp(requester, at);
    await ProcessEvents();

    sender.Configured = false;
    Check(await ProcessAttempts() == 0 && await seed.QueryAsync(db => db.DeliveryLogs.AnyAsync(l => l.RecipientUserId == helper.Id && l.Status == "Pending")),
        "without an approved provider nothing is sent and attempts stay Pending");
    sender.Configured = true;
    sender.Script.Enqueue(PushSendResult.Success("provider-msg-1"));
    await ProcessAttempts();
    var accepted = await seed.QueryAsync(db => db.DeliveryLogs.SingleAsync(l => l.RecipientUserId == helper.Id && l.DeviceTokenId != null));
    Check(accepted.Status == "ProviderAccepted" && accepted.ProviderMessageId == "provider-msg-1" && accepted.CompletedAt != null,
        "provider acceptance recorded (not treated as read)");
    Check(sender.Sent[^1].Token == "synthetic-token-helper-d" && sender.Sent[^1].Message.Summary == "A traveler nearby needs help.",
        "decrypted token sent with generic payload only");

    await Accept(helper, request);
    await ProcessEvents();   // help.assignment.created -> requester (1 h push lifetime)
    sender.Script.Enqueue(PushSendResult.Failure("503"));
    await ProcessAttempts();
    var chain = await seed.QueryAsync(db => db.DeliveryLogs.Where(l => l.RecipientUserId == requester.Id && l.DeviceTokenId != null).OrderBy(l => l.AttemptNo).ToListAsync());
    Check(chain.Count == 2 && chain[0].Status == "FailedTransient" && chain[0].ErrorCode == "503" && chain[1].Status == "RetryPending" &&
          chain[1].AttemptNo == 2 && chain[1].NextAttemptAt >= clock.GetUtcNow().AddSeconds(29) && chain[1].NextAttemptAt <= clock.GetUtcNow().AddSeconds(37),
        "transient 503 -> FailedTransient + new RetryPending attempt 2 at 30 s (+<=20% jitter)");
    Check(await ProcessAttempts() == 0, "retry is not sent before its scheduled time");
    for (var i = 0; i < 3; i++)
    {
        clock.Advance(TimeSpan.FromSeconds(300));
        sender.Script.Enqueue(PushSendResult.Failure("503"));
        await ProcessAttempts();
    }
    chain = await seed.QueryAsync(db => db.DeliveryLogs.Where(l => l.RecipientUserId == requester.Id && l.DeviceTokenId != null).OrderBy(l => l.AttemptNo).ToListAsync());
    Check(chain.Count == 4 && chain[^1].Status == "Failed" && chain[^1].ErrorCode == "RETRY_EXHAUSTED",
        "maximum four sends; attempt 4 ends Failed RETRY_EXHAUSTED with no successor");

    // Invalid token deactivates only that registration.
    var other = await seed.UserAsync("invalid-token-helper", helping: true, location: (at.Item1 + 0.003, at.Item2));
    await Register(other, "install-invalid", "synthetic-token-invalid");
    var requester2 = await seed.UserAsync("delivery-requester2");
    await RequestHelp(requester2, at);
    await ProcessEvents();
    sender.Script.Enqueue(PushSendResult.Failure("UNREGISTERED"));
    await ProcessAttempts();
    var invalid = await seed.QueryAsync(db => db.DeliveryLogs.SingleAsync(l => l.RecipientUserId == other.Id && l.DeviceTokenId != null));
    Check(invalid.Status == "Failed" && invalid.ErrorCode == "INVALID_TOKEN" &&
          !await seed.QueryAsync(db => db.DeviceTokens.Where(t => t.InstallationId == "install-invalid").Select(t => t.IsActive).SingleAsync()),
        "UNREGISTERED -> Failed INVALID_TOKEN and that registration deactivated");

    // Preference turned off after queueing -> Suppressed at send time.
    var late = await seed.UserAsync("late-optout", helping: true, location: (at.Item1 + 0.002, at.Item2));
    await Register(late, "install-late", "synthetic-token-late");
    var requester3 = await seed.UserAsync("delivery-requester3");
    await RequestHelp(requester3, at);
    await ProcessEvents();
    await seed.QueryAsync(db => db.NotificationPreferences.Where(p => p.UserId == late.Id).ExecuteUpdateAsync(s => s.SetProperty(p => p.HelpMePush, false)));
    await ProcessAttempts();
    Check(await seed.QueryAsync(db => db.DeliveryLogs.Where(l => l.RecipientUserId == late.Id && l.DeviceTokenId != null).Select(l => l.Status).SingleAsync()) == "Suppressed",
        "category opt-out after queueing -> Suppressed; inbox history kept");
    Check(await seed.QueryAsync(db => db.Notifications.AnyAsync(n => n.RecipientUserId == late.Id)), "inbox record retained when push suppressed");

    // Crash recovery: a claimed attempt whose worker dies becomes UnknownOutcome + successor.
    var crash = await seed.UserAsync("crash-helper", helping: true, location: (at.Item1 + 0.001, at.Item2));
    await Register(crash, "install-crash", "synthetic-token-crash");
    var requester4 = await seed.UserAsync("delivery-requester4");
    await Register(requester4, "install-requester4", "synthetic-token-requester4");
    var crashRequest = await RequestHelp(requester4, at);
    await ProcessEvents();
    await Accept(crash, crashRequest);
    await ProcessEvents();
    var now = clock.GetUtcNow().UtcDateTime;
    var claimed = await Use<INotificationDeliveryRepository, IReadOnlyList<NotificationDeliveryDto>>(r =>
        r.ClaimDueAttemptsAsync(Guid.NewGuid(), now, now.AddSeconds(120), 100));
    var victim = claimed.Single(c => c.RecipientUserId == requester4.Id);
    clock.Advance(TimeSpan.FromSeconds(121));
    var recovered = await Use<INotificationDeliveryService, int>(s => s.RecoverExpiredLeasesAsync());
    var afterCrash = await seed.QueryAsync(db => db.DeliveryLogs.Where(l => l.NotificationId == victim.NotificationId && l.DeviceTokenId == victim.DeviceTokenId)
        .OrderBy(l => l.AttemptNo).ToListAsync());
    Check(recovered >= 1 && afterCrash[0].Status == "UnknownOutcome" && afterCrash[0].ErrorCode == "LEASE_EXPIRED" &&
          afterCrash.Count == 2 && afterCrash[1].Status == "RetryPending" && afterCrash[1].AttemptNo == 2,
        "expired Sending lease -> UnknownOutcome (counted) + one successor");
    var lateFinalize = await Use<INotificationDeliveryRepository, bool>(r => r.FinalizeAttemptAsync(victim.DeliveryLogId, victim.LeaseOwner!.Value,
        victim.RegistrationGeneration!.Value, "ProviderAccepted", null, "late", clock.GetUtcNow().UtcDateTime, null));
    Check(!lateFinalize, "a late worker cannot finalize a replaced lease");
}));

scenarios.Add(("worker cycle", async () =>
{
    await using var withWorker = Fixture.Build(connection, clock, sender, new()
    {
        ["Notifications:Worker:Enabled"] = "true", ["Notifications:Worker:PollSeconds"] = "5", ["Notifications:Worker:BatchSize"] = "50"
    });
    var worker = withWorker.GetRequiredService<NotificationWorker>();
    var (events, attempts, recovered) = await worker.RunCycleAsync(default);
    Check(events >= 0 && attempts >= 0 && recovered >= 0, "worker cycle runs event, delivery and recovery steps");
}));

scenarios.Add(("HTTP host: auth, session, routes, Swagger", () => HttpSuite.RunAsync(connection, clock, seed, Check)));

foreach (var (name, run) in scenarios)
{
    try { await run(); }
    catch (Exception e) { failures.Add(name); Console.WriteLine($"FAIL [{name}] {e.GetType().Name}: {e.Message}"); }
}
Console.WriteLine($"Notifications SQL results: {passed} checks passed; {failures.Count} scenario(s) failed of {scenarios.Count}");
Console.WriteLine("Database: isolated LocalDB catalogue created for this run | Push provider: FAKE (no network) | Tokens printed: NO");
return failures.Count == 0 ? 0 : 1;
