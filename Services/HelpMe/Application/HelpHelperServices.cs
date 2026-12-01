using Solo_Mate_backend.DTOs.HelpMe;
using Solo_Mate_backend.DTOs.HelpMe.Requests;
using Solo_Mate_backend.DTOs.HelpMe.Responses;
using Solo_Mate_backend.Interfaces.Repositories.HelpMe;
using Solo_Mate_backend.Interfaces.Services.HelpMe;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Repositories.HelpMe;
using Solo_Mate_backend.Services.HelpMe.Authorization;
using Solo_Mate_backend.Services.HelpMe.Contracts;
using Solo_Mate_backend.Services.HelpMe.Eligibility;
using Solo_Mate_backend.Services.HelpMe.Matching;
using Solo_Mate_backend.Services.HelpMe.Notifications;
using Solo_Mate_backend.Services.HelpMe.Validation;
using E = Solo_Mate_backend.Enums;
using L = Solo_Mate_backend.Services.HelpMe.Lifecycle;

namespace Solo_Mate_backend.Services.HelpMe.Application;

public sealed class HelperDiscoveryService(
    HelpMeOperationRunner runner,
    HelpMeModuleOptions options,
    IHelpMeLifecycleRepository lifecycle,
    IHelperEligibilityRepository eligibility) : IHelperDiscoveryService
{
    private readonly HelpRequestValidator _validator = new(options.Validation);

    public async Task<IReadOnlyList<NearbyHelperResponseDto>> DiscoverAsync(Guid authenticatedUserId,
        DiscoverHelpersRequestDto request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var actor = await runner.GetActorAsync(authenticatedUserId, cancellationToken);
        HelpMeOperationRunner.ThrowIfInvalid(_validator.Validate(request));
        var entity = await lifecycle.FindRequestAsync(request.RequestId, cancellationToken);
        if (entity is null || entity.RequesterUserId != actor.UserId) throw new HelpMeOperationException("NOT_FOUND");

        var now = runner.Now();
        var auth = HelpAuthorizationPolicy.CanDiscover(actor, entity.ToSnapshotForRead(), now);
        if (!auth.IsAuthorized) throw new HelpMeOperationException(HelpMeOperationException.CodeFor(auth.Failure));

        var round = Math.Clamp(entity.MatchingRound, 1, options.Matching.MaximumMatchingRounds);
        var radius = options.Matching.GetRadiusForRound(round);
        var candidates = (await eligibility.GetDiscoveryCandidatesAsync(entity.Id, cancellationToken))
            .Where(c => HelperEligibilityPolicy.Evaluate(c, now, options.Matching.LocationFreshness,
                options.Matching.AvailabilityFreshness, radius).CanReceiveOffer)
            // Spec order: availability freshness, then straight-line distance. Never a road ETA.
            .OrderByDescending(c => c.LastAvailabilityAt).ThenBy(c => c.DistanceKm).ToList();

        var names = await lifecycle.GetDisplayNamesAsync(candidates.Select(c => c.HelperUserId).ToList(), cancellationToken);
        return candidates.Select(c => new NearbyHelperResponseDto
        {
            HelperUserId = c.HelperUserId, DisplayName = names[c.HelperUserId],
            // Rounded up to 0.5 km so exact helper positions cannot be triangulated.
            ApproximateDistanceKm = Math.Max(0.5, Math.Ceiling(c.DistanceKm!.Value * 2) / 2)
        }).ToList();
    }
}

public sealed class HelpingModeService(
    HelpMeOperationRunner runner,
    HelpMeModuleOptions options,
    IHelpMeLifecycleRepository lifecycle,
    IHelpOfferRepository offers,
    IHelpAssignmentRepository assignments) : IHelpingModeService
{
    public const string ModeOperation = "helpme.helping-mode.update";
    public const string AvailabilityOperation = "helpme.availability.update";
    private readonly HelpRequestValidator _validator = new(options.Validation);

    public async Task<HelpingModeResponseDto> GetAsync(Guid authenticatedUserId, CancellationToken cancellationToken)
    {
        var actor = await runner.GetActorAsync(authenticatedUserId, cancellationToken);
        return await ReadModeAsync(actor.UserId, cancellationToken);
    }

    private async Task<HelpingModeResponseDto> ReadModeAsync(Guid userId, CancellationToken cancellationToken)
    {
        var preference = await lifecycle.GetPreferenceAsync(userId, cancellationToken);
        var availability = await lifecycle.FindAvailabilityAsync(userId, cancellationToken);
        var active = await assignments.CountActiveByHelperAsync(userId, cancellationToken) > 0;
        var enabled = preference?.HelpingModeEnabled ?? false;
        return new HelpingModeResponseDto
        {
            Enabled = enabled, IsAvailable = availability?.IsAvailable ?? false, HasActiveAssignment = active,
            RequiresAssignmentResolution = !enabled && active, ModeChangedAt = preference?.UpdatedAtUtc,
            Version = preference is null ? HelpMeVersion.Initial : HelpMeVersion.FromTimestamp(preference.UpdatedAtUtc)
        };
    }

    public async Task<HelperAvailabilityResponseDto> GetAvailabilityAsync(Guid authenticatedUserId,
        CancellationToken cancellationToken)
    {
        var actor = await runner.GetActorAsync(authenticatedUserId, cancellationToken);
        var preference = await lifecycle.GetPreferenceAsync(actor.UserId, cancellationToken);
        var saved = await lifecycle.FindAvailabilityAsync(actor.UserId, cancellationToken);
        var now = runner.Now();
        return new HelperAvailabilityResponseDto
        {
            HelpingModeEnabled = preference?.HelpingModeEnabled ?? false,
            IsAvailable = saved?.IsAvailable ?? false,
            HasUsableLocation = saved is not null && saved.LocationCapturedAt is DateTimeOffset at &&
                                saved.LocationSharingConsent && now - at <= options.Matching.LocationFreshness,
            LastAvailabilityAt = saved?.LastAvailabilityAt,
            Version = saved is null ? HelpMeVersion.Initial : HelpMeVersion.FromRowVersion(saved.RowVersion)
        };
    }

    public async Task<HelpingModeResponseDto> UpdateAsync(Guid authenticatedUserId, UpdateHelpingModeRequestDto request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var actor = await runner.GetActorAsync(authenticatedUserId, cancellationToken);
        HelpMeOperationRunner.ThrowIfInvalid(_validator.Validate(request));
        var fingerprint = HelpMeFingerprint.Create(ModeOperation, actor.UserId, actor.UserId,
            ("enabled", request.Enabled), ("version", request.ExpectedVersion));

        await runner.ExecuteAsync(actor, ModeOperation, request.IdempotencyKey, fingerprint, "CONCURRENCY_CONFLICT",
            async (now, ct) =>
            {
                // The preference row belongs to Home/Profile; HelpMe only flips the flag.
                var preference = await lifecycle.GetPreferenceAsync(actor.UserId, ct);
                if (preference is null) return HelpMeOperationRunner.Fail("PREFERENCES_NOT_INITIALIZED");
                if (!ConcurrencyVersionValidator.Matches(request.ExpectedVersion,
                        HelpMeVersion.FromTimestamp(preference.UpdatedAtUtc)))
                    return HelpMeOperationRunner.Fail("VERSION_CONFLICT");

                var change = HelpingModePolicy.EvaluateChange(new HelpingModeChangeContext
                {
                    ActorUserId = actor.UserId, TargetUserId = actor.UserId, IsAuthenticated = actor.IsAuthenticated,
                    IsTraveler = actor.IsTraveler, IsAccountActive = actor.IsAccountActive, IsRestricted = actor.IsRestricted,
                    CurrentMode = preference.HelpingModeEnabled, RequestedMode = request.Enabled,
                    HasPendingOffers = (await offers.GetPendingByHelperAsync(actor.UserId, ct)).Count > 0,
                    HasActiveAssignment = await assignments.CountActiveByHelperAsync(actor.UserId, ct) > 0
                });
                if (!change.IsAuthorized) return HelpMeOperationRunner.Fail("ACCOUNT_NOT_ELIGIBLE");

                if (change.RequiresPersistence &&
                    !await lifecycle.TrySetHelpingModeAsync(actor.UserId, change.ResultingMode,
                        preference.UpdatedAtUtc, now, ct))
                    return HelpMeOperationRunner.Fail("VERSION_CONFLICT");
                // OFF withdraws unaccepted offers; an accepted assignment is preserved (BR16).
                if (change.MustWithdrawPendingOffers) await offers.WithdrawPendingByHelperAsync(actor.UserId, now, ct);
                return HelpMeOperationRunner.Done(actor.UserId);
            }, cancellationToken);

        return await ReadModeAsync(actor.UserId, cancellationToken);
    }

    public async Task<HelperAvailabilityResponseDto> UpdateAvailabilityAsync(Guid authenticatedUserId,
        UpdateHelperAvailabilityRequestDto request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var actor = await runner.GetActorAsync(authenticatedUserId, cancellationToken);
        HelpMeOperationRunner.ThrowIfInvalid(_validator.Validate(request, runner.Now()));
        var fingerprint = HelpMeFingerprint.Create(AvailabilityOperation, actor.UserId, actor.UserId,
            ("available", request.IsAvailable), ("lat", request.Latitude), ("lon", request.Longitude),
            ("captured", request.LocationCapturedAt), ("consent", request.LocationSharingConsent),
            ("version", request.ExpectedVersion));

        await runner.ExecuteAsync(actor, AvailabilityOperation, request.IdempotencyKey, fingerprint,
            "CONCURRENCY_CONFLICT", async (now, ct) =>
            {
                var auth = HelpAuthorizationPolicy.CanUpdateOwnSettings(actor, actor.UserId);
                if (!auth.IsAuthorized) return HelpMeOperationRunner.Fail(auth);
                var existing = await lifecycle.FindAvailabilityAsync(actor.UserId, ct);
                var current = existing is null ? HelpMeVersion.Initial : HelpMeVersion.FromRowVersion(existing.RowVersion);
                if (!ConcurrencyVersionValidator.Matches(request.ExpectedVersion, current))
                    return HelpMeOperationRunner.Fail("VERSION_CONFLICT");
                if (request.IsAvailable && !((await lifecycle.GetPreferenceAsync(actor.UserId, ct))?.HelpingModeEnabled ?? false))
                    return HelpMeOperationRunner.Fail("HELPING_MODE_DISABLED");

                var located = request.IsAvailable && request.Latitude.HasValue && request.Longitude.HasValue;
                var desired = new HelperAvailability
                {
                    HelperUserId = actor.UserId, IsAvailable = request.IsAvailable,
                    Latitude = located ? Math.Round((decimal)request.Latitude!.Value, 6) : null,
                    Longitude = located ? Math.Round((decimal)request.Longitude!.Value, 6) : null,
                    LocationCapturedAt = located ? request.LocationCapturedAt!.Value.ToUniversalTime() : null,
                    LocationSharingConsent = request.LocationSharingConsent,
                    LastAvailabilityAt = now, LastHeartbeatAt = now, UpdatedAt = now
                };
                if (!await lifecycle.TryWriteAvailabilityAsync(desired, existing?.RowVersion, ct))
                    return HelpMeOperationRunner.Fail("VERSION_CONFLICT");
                if (!request.IsAvailable) await offers.WithdrawPendingByHelperAsync(actor.UserId, now, ct);
                return HelpMeOperationRunner.Done(actor.UserId);
            }, cancellationToken);

        var mode = await lifecycle.GetPreferenceAsync(actor.UserId, cancellationToken);
        var saved = await lifecycle.FindAvailabilityAsync(actor.UserId, cancellationToken)
            ?? throw new HelpMeOperationException("NOT_FOUND");
        var now = runner.Now();
        return new HelperAvailabilityResponseDto
        {
            HelpingModeEnabled = mode?.HelpingModeEnabled ?? false, IsAvailable = saved.IsAvailable,
            HasUsableLocation = saved.LocationCapturedAt is DateTimeOffset at && saved.LocationSharingConsent &&
                                now - at <= options.Matching.LocationFreshness,
            LastAvailabilityAt = saved.LastAvailabilityAt, Version = HelpMeVersion.FromRowVersion(saved.RowVersion)
        };
    }
}

public sealed class HelperSkillService(
    HelpMeOperationRunner runner,
    HelpMeModuleOptions options,
    IHelpMeLifecycleRepository lifecycle) : IHelperSkillService
{
    public const string ReplaceOperation = "helpme.skills.replace";

    public async Task<HelperSkillsResponseDto> GetAsync(Guid authenticatedUserId, CancellationToken cancellationToken)
    {
        var actor = await runner.GetActorAsync(authenticatedUserId, cancellationToken);
        return new HelperSkillsResponseDto { CategoryCodes = await lifecycle.GetHelperSkillsAsync(actor.UserId, cancellationToken) };
    }

    public async Task<HelperSkillsResponseDto> ReplaceAsync(Guid authenticatedUserId, UpdateHelperSkillsRequestDto request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var actor = await runner.GetActorAsync(authenticatedUserId, cancellationToken);
        var codes = (request.CategoryCodes ?? Array.Empty<string>()).Distinct(StringComparer.Ordinal).OrderBy(c => c, StringComparer.Ordinal).ToList();
        var errors = new Dictionary<string, string>();
        if (codes.Any(c => !options.Validation.IsAllowedCategory(c))) errors["CategoryCodes"] = "INVALID_CATEGORY";
        if (!IdempotencyKeyValidator.IsValid(request.IdempotencyKey, HelpMeModuleOptions.MaximumIdempotencyKeyLength))
            errors["IdempotencyKey"] = "INVALID_IDEMPOTENCY_KEY";
        if (errors.Count > 0) throw new HelpMeOperationException("VALIDATION_FAILED", errors);

        var fingerprint = HelpMeFingerprint.Create(ReplaceOperation, actor.UserId, actor.UserId, ("codes", codes));
        await runner.ExecuteAsync(actor, ReplaceOperation, request.IdempotencyKey, fingerprint, "CONCURRENCY_CONFLICT",
            async (now, ct) =>
            {
                await lifecycle.ReplaceHelperSkillsAsync(actor.UserId, codes, now, ct);
                return HelpMeOperationRunner.Done(actor.UserId);
            }, cancellationToken);
        return await GetAsync(authenticatedUserId, cancellationToken);
    }
}

public sealed class HelpEmergencyDirectoryService(IHelpEmergencyDirectoryRepository directory)
    : IHelpEmergencyDirectoryService
{
    public async Task<IReadOnlyList<EmergencyContactResponseDto>> GetVerifiedContactsAsync(string countryCode,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(countryCode) || countryCode.Length != 2 || !countryCode.All(char.IsAsciiLetter))
            throw new HelpMeOperationException("VALIDATION_FAILED",
                new Dictionary<string, string> { ["country"] = "INVALID_COUNTRY_CODE" });
        try
        {
            return await directory.GetVerifiedActiveContactsAsync(countryCode.ToUpperInvariant(), cancellationToken);
        }
        catch (HelpMeDirectoryUnavailableException)
        {
            throw new HelpMeOperationException("EMERGENCY_DIRECTORY_UNAVAILABLE");
        }
    }
}

/// <summary>
/// Deterministic, non-AI matching step (Task 03 section 07). Expires stale
/// offers, then follows HelpMatchingPolicy: start the next radius round,
/// wait, or close the request as UNFULFILLED / EXPIRED.
/// </summary>
public sealed class HelpMatchingCoordinator(
    IHelpMeUnitOfWork unitOfWork,
    HelpMeModuleOptions options,
    IHelpMeLifecycleRepository lifecycle,
    IHelpRequestRepository requests,
    IHelpOfferRepository offers,
    IHelperEligibilityRepository eligibility,
    IHelpNotificationOutbox outbox,
    TimeProvider clock) : IHelpMatchingCoordinator
{
    public async Task AdvanceAsync(Guid requestId, CancellationToken cancellationToken)
    {
        var result = await unitOfWork.ExecuteInTransactionAsync(async ct =>
        {
            var now = clock.GetUtcNow().ToUniversalTime();
            var entity = await lifecycle.FindRequestAsync(requestId, ct);
            if (entity is null || entity.Status is not (E.HelpRequestStatus.Searching or E.HelpRequestStatus.WaitingAcceptance))
                return HelpMeOperationRunner.Done(requestId);

            await lifecycle.ExpirePendingOffersAsync(entity.Id, now, ct);
            var pending = await lifecycle.CountPendingValidOffersAsync(entity.Id, now, ct);
            var decision = HelpMatchingPolicy.Evaluate(new HelpMatchingContext
            {
                RequestId = entity.Id, RequestStatus = (L.HelpRequestStatus)entity.Status,
                RequestCreatedAt = entity.CreatedAt, RequestExpiresAt = entity.ExpiresAt,
                CurrentRound = entity.MatchingRound, HasActiveAssignment = false,
                IsCurrentRoundCompleted = entity.MatchingRound > 0 && pending == 0,
                HasPendingValidOffers = pending > 0
            }, now, options.Matching);

            var snapshot = entity.ToSnapshotForRead();
            switch (decision.Action)
            {
                case HelpMatchingAction.StartRound:
                    return await StartRoundAsync(entity, decision, now, ct);
                case HelpMatchingAction.MarkExpired:
                case HelpMatchingAction.MarkUnfulfilled:
                    var next = decision.Action == HelpMatchingAction.MarkExpired
                        ? L.HelpRequestStatus.Expired : L.HelpRequestStatus.Unfulfilled;
                    await offers.WithdrawPendingByRequestAsync(entity.Id, now, ct);
                    if (!await requests.TryTransitionAsync(entity.Id, snapshot.Status, next, snapshot.Version, now, ct))
                        return HelpMeOperationRunner.Fail("CONCURRENCY_CONFLICT");
                    lifecycle.AddHistory(new HelpStatusHistory
                    {
                        HelpRequestId = entity.Id, PreviousRequestStatus = entity.Status,
                        NewRequestStatus = (E.HelpRequestStatus)next,
                        ActionCode = next == L.HelpRequestStatus.Expired ? "REQUEST_EXPIRED" : "REQUEST_UNFULFILLED",
                        OccurredAt = now
                    });
                    return HelpMeOperationRunner.Done(entity.Id);
                default:
                    // Wait/Stop still commits any offer expirations above.
                    return HelpMeOperationRunner.Done(entity.Id);
            }
        }, cancellationToken);

        if (!result.ShouldCommit) throw new HelpMeOperationException(result.FailureCode!);
    }

    private async Task<Transactions.HelpTransactionResult<Guid>> StartRoundAsync(HelpRequest entity,
        HelpMatchingDecision decision, DateTimeOffset now, CancellationToken ct)
    {
        var round = decision.NextRound!.Value;
        var history = await offers.GetByRequestAsync(entity.Id, ct);
        var candidates = (await eligibility.GetDiscoveryCandidatesAsync(entity.Id, ct))
            .Select(c => (Context: c, Result: HelperEligibilityPolicy.Evaluate(c, now, options.Matching.LocationFreshness,
                options.Matching.AvailabilityFreshness, decision.SearchRadiusKm!.Value)))
            .Where(x => x.Result.CanReceiveOffer &&
                        HelpOfferHistoryPolicy.CanIssueNewOffer(entity.Id, x.Context.HelperUserId, history))
            .OrderByDescending(x => x.Context.LastAvailabilityAt).ThenBy(x => x.Context.DistanceKm).ToList();

        foreach (var (context, eligibilityResult) in candidates)
        {
            var offer = new HelpOffer
            {
                Id = Guid.NewGuid(), HelpRequestId = entity.Id, HelperUserId = context.HelperUserId, MatchingRound = round,
                Status = E.HelpOfferStatus.Pending, CreatedAt = now, ExpiresAt = decision.LatestOfferExpiry!.Value,
                UpdatedAt = now
            };
            lifecycle.AddOffer(offer);
            // No push without HelpMe push consent; the offer still appears in the helper inbox.
            if (eligibilityResult.CanReceiveOfferPush)
                await outbox.EnqueueAsync(HelpNotificationEventFactory.OfferCreated(entity.Id, offer.Id,
                    context.HelperUserId, now), ct);
        }

        var moveToWaiting = candidates.Count > 0 && entity.Status == E.HelpRequestStatus.Searching;
        if (!await lifecycle.TrySetMatchingRoundAsync(entity.Id, entity.RowVersion, round, moveToWaiting, now, ct))
            return HelpMeOperationRunner.Fail("CONCURRENCY_CONFLICT");
        lifecycle.AddHistory(new HelpStatusHistory
        {
            HelpRequestId = entity.Id, PreviousRequestStatus = entity.Status,
            NewRequestStatus = moveToWaiting ? E.HelpRequestStatus.WaitingAcceptance : entity.Status,
            ActionCode = candidates.Count > 0 ? "MATCHING_ROUND_OFFERED" : "MATCHING_ROUND_NO_HELPERS",
            Reason = $"round={round};radiusKm={decision.SearchRadiusKm:0.##};offers={candidates.Count}",
            OccurredAt = now
        });
        return HelpMeOperationRunner.Done(entity.Id);
    }
}

/// <summary>
/// Hosted matching/expiry loop. Interval = approved helper heartbeat interval.
/// Registered only when HelpMe:MatchingWorker:Enabled is true.
/// </summary>
public sealed class HelpMeMatchingWorker(
    IServiceScopeFactory scopes,
    HelpMeModuleOptions options,
    ILogger<HelpMeMatchingWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(options.Matching.HelperHeartbeatInterval);
        do
        {
            try
            {
                await RunOnceAsync(scopes, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                logger.LogWarning("HelpMe matching cycle failed: {Error}", exception.GetType().Name);
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    public static async Task<int> RunOnceAsync(IServiceScopeFactory scopes, CancellationToken cancellationToken)
    {
        IReadOnlyList<Guid> ids;
        await using (var scope = scopes.CreateAsyncScope())
            ids = await scope.ServiceProvider.GetRequiredService<IHelpMeLifecycleRepository>()
                .GetMatchingRequestIdsAsync(200, cancellationToken);

        var advanced = 0;
        foreach (var id in ids)
        {
            await using var scope = scopes.CreateAsyncScope();
            try
            {
                await scope.ServiceProvider.GetRequiredService<IHelpMatchingCoordinator>().AdvanceAsync(id, cancellationToken);
                advanced++;
            }
            catch (HelpMeOperationException) { /* concurrent change; next cycle re-evaluates */ }
        }
        return advanced;
    }
}
