using Solo_Mate_backend.DTOs.HelpMe;
using Solo_Mate_backend.DTOs.HelpMe.Requests;
using Solo_Mate_backend.DTOs.HelpMe.Responses;
using Solo_Mate_backend.Interfaces.Repositories.HelpMe;
using Solo_Mate_backend.Interfaces.Services.HelpMe;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Services.HelpMe.Authorization;
using Solo_Mate_backend.Services.HelpMe.Contracts;
using Solo_Mate_backend.Services.HelpMe.Notifications;
using Solo_Mate_backend.Services.HelpMe.Validation;
using Solo_Mate_backend.Services.HelpMe.Workload;
using E = Solo_Mate_backend.Enums;
using L = Solo_Mate_backend.Services.HelpMe.Lifecycle;

namespace Solo_Mate_backend.Services.HelpMe.Application;

public sealed class HelpRequestService(
    HelpMeOperationRunner runner,
    HelpMeModuleOptions options,
    IHelpMeLifecycleRepository lifecycle,
    IHelpRequestRepository requests,
    IHelpAssignmentRepository assignments,
    IHelpNotificationOutbox outbox,
    IHelpCancellationService cancellation,
    IHelpMatchingCoordinator matching,
    ILogger<HelpRequestService> logger) : IHelpRequestService
{
    public const string CreateOperation = "helpme.request.create";
    public const string CompleteOperation = "helpme.request.complete";

    private readonly HelpRequestValidator _validator = new(options.Validation);

    public async Task<HelpRequestResponseDto> CreateAsync(Guid authenticatedUserId, CreateHelpRequestDto request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var actor = await runner.GetActorAsync(authenticatedUserId, cancellationToken);
        var validation = _validator.Validate(request, runner.Now());
        var errors = validation.Errors.ToList();
        if (!HelpApprovedValidationLimits.IsDescriptionLengthValid(request.Details))
            errors.Add(new HelpValidationError(nameof(request.Details), "INVALID_LENGTH"));
        if (errors.Count > 0) throw HelpMeOperationException.Validation(errors);

        var fingerprint = HelpMeFingerprint.Create(CreateOperation, actor.UserId, actor.UserId,
            ("category", request.CategoryCode), ("urgency", request.Urgency), ("details", request.Details),
            ("label", request.LocationLabel), ("lat", request.Latitude), ("lon", request.Longitude),
            ("captured", request.LocationCapturedAt), ("consent", request.LocationSharingConsent));

        var requestId = await runner.ExecuteAsync(actor, CreateOperation, request.IdempotencyKey, fingerprint,
            "ACTIVE_REQUEST_EXISTS", async (now, ct) =>
            {
                var workload = HelpWorkloadPolicy.CanCreateRequest(new HelpWorkloadContext
                {
                    Actor = actor, WorkloadOwnerUserId = actor.UserId,
                    ActiveRequestCount = await requests.CountActiveRequestsAsync(actor.UserId, ct),
                    ActiveAssignmentCount = await assignments.CountActiveByHelperAsync(actor.UserId, ct)
                });
                if (!workload.IsAllowed)
                    return HelpMeOperationRunner.Fail(workload.Failure == HelpWorkloadFailure.ActiveRequestLimitReached
                        ? "ACTIVE_REQUEST_EXISTS" : "ACCOUNT_NOT_ELIGIBLE");

                var hasCoordinates = request.Latitude.HasValue && request.Longitude.HasValue;
                var entity = new HelpRequest
                {
                    Id = Guid.NewGuid(), RequesterUserId = actor.UserId, CategoryCode = request.CategoryCode,
                    UrgencyCode = request.Urgency, Details = request.Details.Trim(), Status = E.HelpRequestStatus.Searching,
                    LocationLabel = string.IsNullOrWhiteSpace(request.LocationLabel) ? null : request.LocationLabel.Trim(),
                    Latitude = hasCoordinates ? Math.Round((decimal)request.Latitude!.Value, 6) : null,
                    Longitude = hasCoordinates ? Math.Round((decimal)request.Longitude!.Value, 6) : null,
                    LocationCapturedAt = hasCoordinates ? request.LocationCapturedAt!.Value.ToUniversalTime() : null,
                    LocationSharingConsent = request.LocationSharingConsent,
                    IsLocationSharingActive = request.LocationSharingConsent && hasCoordinates,
                    MatchingRound = 0, CreatedAt = now, UpdatedAt = now,
                    ExpiresAt = now.Add(options.Matching.OverallMatchingDeadline)
                };
                lifecycle.AddRequest(entity);
                lifecycle.AddHistory(new HelpStatusHistory
                {
                    HelpRequestId = entity.Id, NewRequestStatus = E.HelpRequestStatus.Searching,
                    ActorUserId = actor.UserId, ActionCode = "REQUEST_CREATED", OccurredAt = now
                });
                await outbox.EnqueueAsync(HelpNotificationEventFactory.RequestAvailable(entity.Id, actor.UserId, now), ct);
                return HelpMeOperationRunner.Done(entity.Id);
            }, cancellationToken);

        // Matching is a separate system transaction; the worker retries if this attempt fails.
        try { await matching.AdvanceAsync(requestId, cancellationToken); }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning("HelpMe initial matching deferred for request {RequestId}: {Error}",
                requestId, exception.GetType().Name);
        }

        return await GetAsync(authenticatedUserId, requestId, cancellationToken);
    }

    public async Task<HelpRequestResponseDto> GetAsync(Guid authenticatedUserId, Guid requestId,
        CancellationToken cancellationToken)
    {
        var actor = await runner.GetActorAsync(authenticatedUserId, cancellationToken);
        var request = await lifecycle.FindRequestAsync(requestId, cancellationToken);
        if (request is null || !HelpReadAccessPolicy.CanReadRequest(actor, request.ToSnapshotForRead()))
            throw new HelpMeOperationException("NOT_FOUND");
        var assignment = await lifecycle.FindAssignmentByRequestAsync(requestId, cancellationToken);
        return HelpMeResponseMapper.ToDto(request, assignment, actor, runner.Now(), options);
    }

    public async Task<IReadOnlyList<HelpRequestResponseDto>> GetMyRequestsAsync(Guid authenticatedUserId,
        CancellationToken cancellationToken)
    {
        var actor = await runner.GetActorAsync(authenticatedUserId, cancellationToken);
        var now = runner.Now();
        var list = new List<HelpRequestResponseDto>();
        foreach (var request in await lifecycle.GetRequestsByRequesterAsync(actor.UserId, cancellationToken))
        {
            var assignment = await lifecycle.FindAssignmentByRequestAsync(request.Id, cancellationToken);
            list.Add(HelpMeResponseMapper.ToDto(request, assignment, actor, now, options));
        }
        return list;
    }

    public async Task<HelpRequestResponseDto> CancelAsync(Guid authenticatedUserId, CancelHelpRequestDto request,
        CancellationToken cancellationToken)
    {
        // Delegates entirely to the centralized cancellation service (contract requirement).
        var result = await cancellation.CancelRequestAsync(authenticatedUserId, request, cancellationToken);
        if (!result.ShouldCommit) throw new HelpMeOperationException(result.FailureCode!);
        return await GetAsync(authenticatedUserId, request.RequestId, cancellationToken);
    }

    public async Task<HelpRequestResponseDto> CompleteAsync(Guid authenticatedUserId, CompleteHelpRequestDto request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var actor = await runner.GetActorAsync(authenticatedUserId, cancellationToken);
        HelpMeOperationRunner.ThrowIfInvalid(_validator.Validate(request));
        var fingerprint = HelpMeFingerprint.Create(CompleteOperation, actor.UserId, request.RequestId,
            ("version", request.ExpectedVersion));

        await runner.ExecuteAsync(actor, CompleteOperation, request.IdempotencyKey, fingerprint, "CONCURRENCY_CONFLICT",
            async (now, ct) =>
            {
                var entity = await lifecycle.FindRequestAsync(request.RequestId, ct);
                if (entity is null || entity.RequesterUserId != actor.UserId) return HelpMeOperationRunner.Fail("NOT_FOUND");
                var snapshot = entity.ToSnapshotForRead();
                if (!ConcurrencyVersionValidator.Matches(request.ExpectedVersion, snapshot.Version))
                    return HelpMeOperationRunner.Fail("VERSION_CONFLICT");
                var view = await lifecycle.FindAssignmentByRequestAsync(entity.Id, ct);
                if (view is null) return HelpMeOperationRunner.Fail("INVALID_STATE");
                var assignment = view.Assignment.ToSnapshotForRead();

                var auth = HelpAuthorizationPolicy.CanComplete(actor, snapshot, assignment);
                if (!auth.IsAuthorized) return HelpMeOperationRunner.Fail(auth);

                if (!await assignments.TryTransitionAsync(assignment.AssignmentId, L.AssignmentStatus.Arrived,
                        L.AssignmentStatus.Completed, assignment.Version, now, ct) ||
                    !await requests.TryTransitionAsync(entity.Id, L.HelpRequestStatus.Arrived,
                        L.HelpRequestStatus.Completed, snapshot.Version, now, ct))
                    return HelpMeOperationRunner.Fail("CONCURRENCY_CONFLICT");

                lifecycle.AddHistory(new HelpStatusHistory
                {
                    HelpRequestId = entity.Id, HelpAssignmentId = assignment.AssignmentId,
                    PreviousRequestStatus = E.HelpRequestStatus.Arrived, NewRequestStatus = E.HelpRequestStatus.Completed,
                    PreviousAssignmentStatus = E.AssignmentStatus.Arrived, NewAssignmentStatus = E.AssignmentStatus.Completed,
                    ActorUserId = actor.UserId, ActionCode = "REQUEST_COMPLETED", OccurredAt = now
                });
                await outbox.EnqueueAsync(HelpNotificationEventFactory.RequestCompleted(entity.Id,
                    assignment.AssignmentId, actor.UserId, assignment.HelperUserId, now), ct);
                return HelpMeOperationRunner.Done(entity.Id);
            }, cancellationToken);

        return await GetAsync(authenticatedUserId, request.RequestId, cancellationToken);
    }
}

public sealed class HelpRequestTimelineService(HelpMeOperationRunner runner, IHelpMeLifecycleRepository lifecycle)
    : IHelpRequestTimelineService
{
    public async Task<IReadOnlyList<HelpStatusHistoryResponseDto>> GetEventsAsync(Guid authenticatedUserId,
        Guid requestId, CancellationToken cancellationToken)
    {
        var actor = await runner.GetActorAsync(authenticatedUserId, cancellationToken);
        var request = await lifecycle.FindRequestAsync(requestId, cancellationToken);
        if (request is null || !HelpReadAccessPolicy.CanReadStatusHistory(actor, request.ToSnapshotForRead()))
            throw new HelpMeOperationException("NOT_FOUND");
        return (await lifecycle.GetHistoryAsync(requestId, cancellationToken)).Select(h => new HelpStatusHistoryResponseDto
        {
            HistoryId = h.Id, RequestId = h.HelpRequestId,
            FromStatus = (L.HelpRequestStatus?)h.PreviousRequestStatus,
            ToStatus = (L.HelpRequestStatus)h.NewRequestStatus, OccurredAt = h.OccurredAt
        }).ToList();
    }
}

public sealed class HelpMeReferenceService(HelpMeModuleOptions options) : IHelpMeReferenceService
{
    public HelpCategoriesResponseDto GetCategories() =>
        new() { Categories = options.Categories, Urgencies = options.Urgencies };
}

internal static class HelpMeEntitySnapshots
{
    public static HelpRequestSnapshot ToSnapshotForRead(this HelpRequest r) => new()
    {
        RequestId = r.Id, RequesterUserId = r.RequesterUserId, CategoryCode = r.CategoryCode,
        Status = (L.HelpRequestStatus)r.Status, CreatedAt = r.CreatedAt, ExpiresAt = r.ExpiresAt,
        Version = HelpMeVersion.FromRowVersion(r.RowVersion)
    };

    public static HelpAssignmentSnapshot ToSnapshotForRead(this HelpAssignment a) => new()
    {
        AssignmentId = a.Id, RequestId = a.HelpRequestId, OfferId = a.HelpOfferId, HelperUserId = a.HelperUserId,
        Status = (L.AssignmentStatus)a.Status, Version = HelpMeVersion.FromRowVersion(a.RowVersion)
    };

    public static HelpOfferSnapshot ToSnapshotForRead(this HelpOffer o) => new()
    {
        OfferId = o.Id, RequestId = o.HelpRequestId, HelperUserId = o.HelperUserId,
        Status = (L.HelpOfferStatus)o.Status, ExpiresAt = o.ExpiresAt, Version = HelpMeVersion.FromRowVersion(o.RowVersion)
    };
}
