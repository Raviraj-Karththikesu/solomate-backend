using Solo_Mate_backend.DTOs.HelpMe.Requests;
using Solo_Mate_backend.DTOs.HelpMe.Responses;
using Solo_Mate_backend.Interfaces.Repositories.HelpMe;
using Solo_Mate_backend.Interfaces.Services.HelpMe;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Services.HelpMe.Authorization;
using Solo_Mate_backend.Services.HelpMe.Cancellation;
using Solo_Mate_backend.Services.HelpMe.Contracts;
using Solo_Mate_backend.Services.HelpMe.Eligibility;
using Solo_Mate_backend.Services.HelpMe.Idempotency;
using Solo_Mate_backend.Services.HelpMe.Notifications;
using Solo_Mate_backend.Services.HelpMe.Transactions;
using Solo_Mate_backend.Services.HelpMe.Validation;
using Solo_Mate_backend.Services.HelpMe.Workload;
using E = Solo_Mate_backend.Enums;
using L = Solo_Mate_backend.Services.HelpMe.Lifecycle;

namespace Solo_Mate_backend.Services.HelpMe.Application;

public sealed class HelpOfferService(
    HelpMeOperationRunner runner,
    HelpMeModuleOptions options,
    IHelpMeLifecycleRepository lifecycle,
    IHelpRequestRepository requests,
    IHelpOfferRepository offers,
    IHelpAssignmentRepository assignments,
    IHelperEligibilityRepository eligibility,
    IHelpNotificationOutbox outbox) : IHelpOfferService
{
    public const string RespondOperation = "helpme.offer.respond";
    private readonly HelpRequestValidator _validator = new(options.Validation);

    public async Task<IReadOnlyList<HelpOfferResponseDto>> GetMyPendingOffersAsync(Guid authenticatedUserId,
        CancellationToken cancellationToken)
    {
        var actor = await runner.GetActorAsync(authenticatedUserId, cancellationToken);
        var now = runner.Now();
        var views = await lifecycle.GetPendingOffersForHelperAsync(actor.UserId, now, cancellationToken);
        var visible = new List<HelpOfferResponseDto>();
        foreach (var view in views)
        {
            var blocked = await lifecycle.HasBlockRelationshipAsync(actor.UserId, view.Request.RequesterUserId, cancellationToken);
            if (HelpReadAccessPolicy.CanReadOffer(actor, view.Request.ToSnapshotForRead(), view.Offer.ToSnapshotForRead(), blocked))
                visible.Add(HelpMeResponseMapper.ToDto(view, actor, now, options));
        }
        return visible;
    }

    public async Task<HelpOfferResponseDto> GetAsync(Guid authenticatedUserId, Guid offerId,
        CancellationToken cancellationToken)
    {
        var actor = await runner.GetActorAsync(authenticatedUserId, cancellationToken);
        var view = await lifecycle.FindOfferAsync(offerId, cancellationToken);
        if (view is null) throw new HelpMeOperationException("NOT_FOUND");
        var blocked = await lifecycle.HasBlockRelationshipAsync(actor.UserId, view.Request.RequesterUserId, cancellationToken);
        if (!HelpReadAccessPolicy.CanReadOffer(actor, view.Request.ToSnapshotForRead(), view.Offer.ToSnapshotForRead(), blocked))
            throw new HelpMeOperationException("NOT_FOUND");
        return HelpMeResponseMapper.ToDto(view, actor, runner.Now(), options);
    }

    public async Task<HelpOfferResponseDto> RespondAsync(Guid authenticatedUserId, RespondToHelpOfferRequestDto request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var actor = await runner.GetActorAsync(authenticatedUserId, cancellationToken);
        HelpMeOperationRunner.ThrowIfInvalid(_validator.Validate(request));
        var fingerprint = HelpMeFingerprint.Create(RespondOperation, actor.UserId, request.OfferId,
            ("accept", request.Accept), ("version", request.ExpectedVersion));

        await runner.ExecuteAsync(actor, RespondOperation, request.IdempotencyKey, fingerprint,
            "HELP_REQUEST_ALREADY_ASSIGNED", async (now, ct) =>
            {
                var view = await lifecycle.FindOfferAsync(request.OfferId, ct);
                if (view is null || view.Offer.HelperUserId != actor.UserId) return HelpMeOperationRunner.Fail("NOT_FOUND");
                var offer = view.Offer.ToSnapshotForRead();
                var helpRequest = view.Request.ToSnapshotForRead();
                if (!ConcurrencyVersionValidator.Matches(request.ExpectedVersion, offer.Version))
                    return HelpMeOperationRunner.Fail("VERSION_CONFLICT");

                var assignmentExists = await assignments.GetByRequestIdAsync(helpRequest.RequestId, ct) is not null;
                var blocked = await lifecycle.HasBlockRelationshipAsync(actor.UserId, helpRequest.RequesterUserId, ct);
                var eligible = false;
                if (request.Accept)
                {
                    var context = await eligibility.GetEligibilityContextAsync(helpRequest.RequestId, actor.UserId, ct);
                    var round = Math.Max(1, view.Offer.MatchingRound);
                    eligible = context is not null && HelperEligibilityPolicy.Evaluate(context, now,
                        options.Matching.LocationFreshness, options.Matching.AvailabilityFreshness,
                        options.Matching.GetRadiusForRound(Math.Min(round, options.Matching.MaximumMatchingRounds))).CanReceiveOffer;
                }

                var auth = HelpAuthorizationPolicy.CanRespondToOffer(actor, helpRequest, offer, request.Accept,
                    eligible, blocked, assignmentExists, now);
                if (!auth.IsAuthorized) return HelpMeOperationRunner.Fail(auth);

                if (!request.Accept)
                {
                    if (!await offers.TryTransitionAsync(offer.OfferId, L.HelpOfferStatus.Pending,
                            L.HelpOfferStatus.Declined, offer.Version, now, ct))
                        return HelpMeOperationRunner.Fail("CONCURRENCY_CONFLICT");
                    lifecycle.AddHistory(new HelpStatusHistory
                    {
                        HelpRequestId = helpRequest.RequestId, HelpOfferId = offer.OfferId,
                        PreviousRequestStatus = (E.HelpRequestStatus)helpRequest.Status,
                        NewRequestStatus = (E.HelpRequestStatus)helpRequest.Status,
                        ActorUserId = actor.UserId, ActionCode = "OFFER_DECLINED", OccurredAt = now
                    });
                    return HelpMeOperationRunner.Done(offer.OfferId);
                }

                var workload = HelpWorkloadPolicy.CanAcceptAssignment(new HelpWorkloadContext
                {
                    Actor = actor, WorkloadOwnerUserId = actor.UserId, ActiveRequestCount = 0,
                    ActiveAssignmentCount = await assignments.CountActiveByHelperAsync(actor.UserId, ct)
                });
                if (!workload.IsAllowed) return HelpMeOperationRunner.Fail("ACTIVE_ASSIGNMENT_EXISTS");

                if (!await offers.TryTransitionAsync(offer.OfferId, L.HelpOfferStatus.Pending,
                        L.HelpOfferStatus.Accepted, offer.Version, now, ct))
                    return HelpMeOperationRunner.Fail("OFFER_EXPIRED");
                // First valid accept wins: the request row version guards the race.
                if (!await requests.TryTransitionAsync(helpRequest.RequestId, L.HelpRequestStatus.WaitingAcceptance,
                        L.HelpRequestStatus.Accepted, helpRequest.Version, now, ct))
                    return HelpMeOperationRunner.Fail("HELP_REQUEST_ALREADY_ASSIGNED");
                await offers.WithdrawPendingByRequestAsync(helpRequest.RequestId, now, ct);

                var assignment = new HelpAssignment
                {
                    Id = Guid.NewGuid(), HelpRequestId = helpRequest.RequestId, HelpOfferId = offer.OfferId,
                    HelperUserId = actor.UserId, Status = E.AssignmentStatus.Assigned, AssignedAt = now, UpdatedAt = now
                };
                lifecycle.AddAssignment(assignment);
                lifecycle.AddHistory(new HelpStatusHistory
                {
                    HelpRequestId = helpRequest.RequestId, HelpAssignmentId = assignment.Id, HelpOfferId = offer.OfferId,
                    PreviousRequestStatus = E.HelpRequestStatus.WaitingAcceptance, NewRequestStatus = E.HelpRequestStatus.Accepted,
                    NewAssignmentStatus = E.AssignmentStatus.Assigned, ActorUserId = actor.UserId,
                    ActionCode = "OFFER_ACCEPTED", OccurredAt = now
                });
                await outbox.EnqueueAsync(HelpNotificationEventFactory.AssignmentCreated(helpRequest.RequestId,
                    assignment.Id, actor.UserId, helpRequest.RequesterUserId, now), ct);
                return HelpMeOperationRunner.Done(offer.OfferId);
            }, cancellationToken);

        return await GetAsync(authenticatedUserId, request.OfferId, cancellationToken);
    }
}

public sealed class HelpAssignmentService(
    HelpMeOperationRunner runner,
    HelpMeModuleOptions options,
    IHelpMeLifecycleRepository lifecycle,
    IHelpRequestRepository requests,
    IHelpAssignmentRepository assignments) : IHelpAssignmentService
{
    public const string ProgressOperation = "helpme.assignment.progress";
    private readonly HelpRequestValidator _validator = new(options.Validation);

    public async Task<AssignmentResponseDto> GetAsync(Guid authenticatedUserId, Guid assignmentId,
        CancellationToken cancellationToken)
    {
        var actor = await runner.GetActorAsync(authenticatedUserId, cancellationToken);
        var view = await lifecycle.FindAssignmentAsync(assignmentId, cancellationToken);
        if (view is null) throw new HelpMeOperationException("NOT_FOUND");
        var request = await lifecycle.FindRequestAsync(view.Assignment.HelpRequestId, cancellationToken);
        var blocked = await lifecycle.HasBlockRelationshipAsync(view.Assignment.HelperUserId, view.RequesterUserId, cancellationToken);
        if (request is null || !HelpReadAccessPolicy.CanReadAssignment(actor, request.ToSnapshotForRead(),
                view.Assignment.ToSnapshotForRead(), blocked))
            throw new HelpMeOperationException("NOT_FOUND");
        return HelpMeResponseMapper.ToDto(view);
    }

    public async Task<IReadOnlyList<AssignmentResponseDto>> GetMineAsync(Guid authenticatedUserId,
        CancellationToken cancellationToken)
    {
        var actor = await runner.GetActorAsync(authenticatedUserId, cancellationToken);
        var ids = await assignments.ListActiveIdsByHelperAsync(actor.UserId, cancellationToken);
        var result = new List<AssignmentResponseDto>();
        foreach (var id in ids)
        {
            var view = await lifecycle.FindAssignmentAsync(id, cancellationToken);
            if (view is not null) result.Add(HelpMeResponseMapper.ToDto(view));
        }
        return result;
    }

    public async Task<AssignmentResponseDto> UpdateProgressAsync(Guid authenticatedUserId,
        UpdateAssignmentProgressRequestDto request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var actor = await runner.GetActorAsync(authenticatedUserId, cancellationToken);
        HelpMeOperationRunner.ThrowIfInvalid(_validator.Validate(request));
        var fingerprint = HelpMeFingerprint.Create(ProgressOperation, actor.UserId, request.AssignmentId,
            ("status", (int)request.NewStatus), ("version", request.ExpectedVersion));

        await runner.ExecuteAsync(actor, ProgressOperation, request.IdempotencyKey, fingerprint, "CONCURRENCY_CONFLICT",
            async (now, ct) =>
            {
                var view = await lifecycle.FindAssignmentAsync(request.AssignmentId, ct);
                if (view is null || view.Assignment.HelperUserId != actor.UserId) return HelpMeOperationRunner.Fail("NOT_FOUND");
                var assignment = view.Assignment.ToSnapshotForRead();
                if (!ConcurrencyVersionValidator.Matches(request.ExpectedVersion, assignment.Version))
                    return HelpMeOperationRunner.Fail("VERSION_CONFLICT");
                var entity = await lifecycle.FindRequestAsync(assignment.RequestId, ct);
                if (entity is null) return HelpMeOperationRunner.Fail("NOT_FOUND");
                var helpRequest = entity.ToSnapshotForRead();

                var auth = HelpAuthorizationPolicy.CanUpdateProgress(actor, helpRequest, assignment, request.NewStatus);
                if (!auth.IsAuthorized) return HelpMeOperationRunner.Fail(auth);

                var requestNext = request.NewStatus == L.AssignmentStatus.OnTheWay
                    ? L.HelpRequestStatus.OnTheWay : L.HelpRequestStatus.Arrived;
                if (!await assignments.TryTransitionAsync(assignment.AssignmentId, assignment.Status, request.NewStatus,
                        assignment.Version, now, ct) ||
                    !await requests.TryTransitionAsync(helpRequest.RequestId, helpRequest.Status, requestNext,
                        helpRequest.Version, now, ct))
                    return HelpMeOperationRunner.Fail("CONCURRENCY_CONFLICT");

                lifecycle.AddHistory(new HelpStatusHistory
                {
                    HelpRequestId = helpRequest.RequestId, HelpAssignmentId = assignment.AssignmentId,
                    PreviousRequestStatus = (E.HelpRequestStatus)helpRequest.Status,
                    NewRequestStatus = (E.HelpRequestStatus)requestNext,
                    PreviousAssignmentStatus = (E.AssignmentStatus)assignment.Status,
                    NewAssignmentStatus = (E.AssignmentStatus)request.NewStatus,
                    ActorUserId = actor.UserId,
                    ActionCode = request.NewStatus == L.AssignmentStatus.OnTheWay ? "HELPER_ON_THE_WAY" : "HELPER_ARRIVED",
                    OccurredAt = now
                });
                return HelpMeOperationRunner.Done(assignment.AssignmentId);
            }, cancellationToken);

        return await GetAsync(authenticatedUserId, request.AssignmentId, cancellationToken);
    }
}

/// <summary>
/// Centralized cancellation. Requester cancellation closes the request. Assigned-helper
/// withdrawal cancels only the assignment and returns the request to Searching, so matching
/// offers it to other helpers (never the helper who withdrew). Both withdraw pending offers,
/// stop location sharing and record history in one transaction.
/// </summary>
public sealed class HelpCancellationService(
    HelpMeOperationRunner runner,
    IHelpMeLifecycleRepository lifecycle,
    IHelpRequestRepository requests,
    IHelpOfferRepository offers,
    IHelpAssignmentRepository assignments,
    IHelpNotificationOutbox outbox) : IHelpCancellationService
{
    public async Task<HelpTransactionResult<HelpCancellationDecision>> CancelRequestAsync(Guid authenticatedUserId,
        CancelHelpRequestDto request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var actor = await runner.GetActorAsync(authenticatedUserId, cancellationToken);
        HelpCancellationOperationContext operation;
        try
        {
            operation = HelpCancellationOperationContextFactory.CreateForRequesterCancellation(
                actor, request, HelpMeModuleOptions.MaximumIdempotencyKeyLength);
        }
        catch (ArgumentException)
        {
            throw new HelpMeOperationException("VALIDATION_FAILED",
                new HelpCancellationValidator(HelpApprovedValidationLimits.MaximumCancellationReasonLength,
                    HelpMeModuleOptions.MaximumIdempotencyKeyLength).Validate(request));
        }

        return await RunAsync(actor, operation, async ct =>
        {
            var entity = await lifecycle.FindRequestAsync(request.RequestId, ct);
            if (entity is null || entity.RequesterUserId != actor.UserId) return null;
            var view = await lifecycle.FindAssignmentByRequestAsync(entity.Id, ct);
            return (entity, view);
        }, request.ExpectedVersion, versionOfRequest: true, cancellationToken);
    }

    public async Task<HelpTransactionResult<HelpCancellationDecision>> WithdrawAssignmentAsync(Guid authenticatedUserId,
        WithdrawHelpAssignmentRequestDto request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var actor = await runner.GetActorAsync(authenticatedUserId, cancellationToken);
        HelpCancellationOperationContext operation;
        try
        {
            operation = HelpCancellationOperationContextFactory.CreateForHelperWithdrawal(
                actor, request, HelpMeModuleOptions.MaximumIdempotencyKeyLength);
        }
        catch (ArgumentException)
        {
            throw new HelpMeOperationException("VALIDATION_FAILED",
                new HelpCancellationValidator(HelpApprovedValidationLimits.MaximumCancellationReasonLength,
                    HelpMeModuleOptions.MaximumIdempotencyKeyLength).Validate(request));
        }

        return await RunAsync(actor, operation, async ct =>
        {
            var view = await lifecycle.FindAssignmentAsync(request.AssignmentId, ct);
            if (view is null || view.Assignment.HelperUserId != actor.UserId) return null;
            var entity = await lifecycle.FindRequestAsync(view.Assignment.HelpRequestId, ct);
            return entity is null ? null : (entity, view);
        }, request.ExpectedVersion, versionOfRequest: false, cancellationToken);
    }

    private async Task<HelpTransactionResult<HelpCancellationDecision>> RunAsync(HelpActorContext actor,
        HelpCancellationOperationContext operation,
        Func<CancellationToken, Task<(HelpRequest Request, HelpAssignmentView? Assignment)?>> load,
        string expectedVersion, bool versionOfRequest, CancellationToken cancellationToken)
    {
        HelpCancellationDecision? decision = null;
        var result = await runner.RunAsync(actor, operation.OperationName, operation.IdempotencyKey,
            operation.PayloadFingerprint, "CONCURRENCY_CONFLICT", async (now, ct) =>
            {
                var loaded = await load(ct);
                if (loaded is null) return HelpMeOperationRunner.Fail("NOT_FOUND");
                var (entity, view) = loaded.Value;
                var snapshot = entity.ToSnapshotForRead();
                // Closed assignments are history; only an active one participates in cancellation.
                var active = view is not null && HelpWorkloadPolicy.IsActiveAssignmentStatus((L.AssignmentStatus)view.Assignment.Status)
                    ? view.Assignment.ToSnapshotForRead() : null;
                if (!versionOfRequest && active is null) return HelpMeOperationRunner.Fail("INVALID_STATE");

                var currentVersion = versionOfRequest ? snapshot.Version : active!.Version;
                if (!ConcurrencyVersionValidator.Matches(expectedVersion, currentVersion))
                    return HelpMeOperationRunner.Fail("VERSION_CONFLICT");

                var context = new HelpCancellationContext
                {
                    Actor = actor, Request = snapshot, Assignment = active, Action = operation.Action
                };
                decision = HelpCancellationPolicy.Evaluate(context);
                if (!decision.IsAllowed || !L.HelpCancellationTransitionPolicy.CanCancel(context))
                    return HelpMeOperationRunner.Fail(decision.Failure switch
                    {
                        HelpCancellationFailure.OwnershipRequired or HelpCancellationFailure.AssignedHelperRequired => "NOT_FOUND",
                        HelpCancellationFailure.UnauthorizedActor => "ACCOUNT_NOT_ELIGIBLE",
                        _ => "INVALID_STATE"
                    });

                var pending = (await offers.GetByRequestAsync(snapshot.RequestId, ct))
                    .Where(o => o.Status == L.HelpOfferStatus.Pending).ToList();
                var resumeSearch = operation.Action == HelpCancellationAction.HelperWithdrawal;
                var nextStatus = resumeSearch ? L.HelpRequestStatus.Searching : L.HelpRequestStatus.Cancelled;
                // A withdrawal does not cancel the requester's request, so no "cancelled" event is sent.
                var events = resumeSearch
                    ? Array.Empty<HelpNotificationEvent>()
                    : HelpCancellationNotificationPolicy.CreateEvents(context, pending, now);

                await offers.WithdrawPendingByRequestAsync(snapshot.RequestId, now, ct);
                if (active is not null &&
                    !await assignments.TryTransitionAsync(active.AssignmentId, active.Status, L.AssignmentStatus.Cancelled,
                        active.Version, now, ct))
                    return HelpMeOperationRunner.Fail("CONCURRENCY_CONFLICT");
                if (!await requests.TryTransitionAsync(snapshot.RequestId, snapshot.Status, nextStatus,
                        snapshot.Version, now, ct))
                    return HelpMeOperationRunner.Fail("CONCURRENCY_CONFLICT");

                lifecycle.AddHistory(new HelpStatusHistory
                {
                    HelpRequestId = snapshot.RequestId, HelpAssignmentId = active?.AssignmentId,
                    PreviousRequestStatus = (E.HelpRequestStatus)snapshot.Status, NewRequestStatus = (E.HelpRequestStatus)nextStatus,
                    PreviousAssignmentStatus = active is null ? null : (E.AssignmentStatus)active.Status,
                    NewAssignmentStatus = active is null ? null : E.AssignmentStatus.Cancelled,
                    ActorUserId = actor.UserId, Reason = operation.Reason,
                    ActionCode = operation.Action == HelpCancellationAction.RequesterCancellation
                        ? "REQUEST_CANCELLED" : "HELPER_WITHDREW",
                    OccurredAt = now
                });
                foreach (var notification in events) await outbox.EnqueueAsync(notification, ct);
                return HelpMeOperationRunner.Done(operation.ResourceId);
            }, cancellationToken);

        if (!result.ShouldCommit) return HelpTransactionResult<HelpCancellationDecision>.Rollback(result.FailureCode!);
        // A committed replay reports the same closed outcome without re-evaluating mutable state.
        return HelpTransactionResult<HelpCancellationDecision>.Commit(decision ?? new HelpCancellationDecision
        {
            Failure = HelpCancellationFailure.None, NewRequestStatus = L.HelpRequestStatus.Cancelled,
            MustWithdrawPendingOffers = true, MustStopLocationSharing = true, MustRecordHistory = true,
            MustGenerateNotificationEvents = true, MustPersistIdempotencyResult = true
        });
    }
}

public sealed class HelpFeedbackService(
    HelpMeOperationRunner runner,
    HelpMeModuleOptions options,
    IHelpMeLifecycleRepository lifecycle,
    IHelpFeedbackRepository feedback) : IHelpFeedbackService
{
    public const string SubmitOperation = "helpme.feedback.submit";
    private readonly HelpRequestValidator _validator = new(options.Validation);

    public async Task<HelpFeedbackResponseDto> SubmitAsync(Guid authenticatedUserId, SubmitHelpFeedbackRequestDto request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var actor = await runner.GetActorAsync(authenticatedUserId, cancellationToken);
        var validation = _validator.Validate(request).Errors.ToList();
        if (!HelpApprovedValidationLimits.IsFeedbackRatingValid(request.Stars))
            validation.Add(new HelpValidationError(nameof(request.Stars), "INVALID_RATING"));
        if (!HelpApprovedValidationLimits.IsFeedbackCommentLengthValid(request.Comment))
            validation.Add(new HelpValidationError(nameof(request.Comment), "MAXIMUM_LENGTH_EXCEEDED"));
        if (validation.Count > 0) throw HelpMeOperationException.Validation(validation);

        var comment = string.IsNullOrWhiteSpace(request.Comment) ? null : request.Comment.Trim();
        var fingerprint = HelpMeFingerprint.Create(SubmitOperation, actor.UserId, request.RequestId,
            ("stars", request.Stars), ("comment", comment));

        await runner.ExecuteAsync(actor, SubmitOperation, request.IdempotencyKey, fingerprint,
            "FEEDBACK_ALREADY_SUBMITTED", async (now, ct) =>
            {
                var entity = await lifecycle.FindRequestAsync(request.RequestId, ct);
                if (entity is null || entity.RequesterUserId != actor.UserId) return HelpMeOperationRunner.Fail("NOT_FOUND");
                var view = await lifecycle.FindAssignmentByRequestAsync(entity.Id, ct);
                if (view is null) return HelpMeOperationRunner.Fail("INVALID_STATE");
                var auth = HelpAuthorizationPolicy.CanSubmitFeedback(actor, entity.ToSnapshotForRead(),
                    view.Assignment.ToSnapshotForRead(), await feedback.ExistsAsync(entity.Id, ct));
                if (!auth.IsAuthorized) return HelpMeOperationRunner.Fail(auth);

                var id = Guid.NewGuid();
                await feedback.AddAsync(new HelpFeedbackSnapshot
                {
                    FeedbackId = id, RequestId = entity.Id, RaterUserId = actor.UserId,
                    HelperUserId = view.Assignment.HelperUserId, Stars = request.Stars, Comment = comment, CreatedAt = now
                }, ct);
                return HelpMeOperationRunner.Done(id);
            }, cancellationToken);

        return await GetAsync(authenticatedUserId, request.RequestId, cancellationToken)
            ?? throw new HelpMeOperationException("NOT_FOUND");
    }

    public async Task<HelpFeedbackResponseDto?> GetAsync(Guid authenticatedUserId, Guid requestId,
        CancellationToken cancellationToken)
    {
        var actor = await runner.GetActorAsync(authenticatedUserId, cancellationToken);
        var entity = await lifecycle.FindRequestAsync(requestId, cancellationToken);
        if (entity is null || !HelpReadAccessPolicy.CanReadRequest(actor, entity.ToSnapshotForRead()))
            throw new HelpMeOperationException("NOT_FOUND");
        var item = await feedback.GetByRequestIdAsync(requestId, cancellationToken);
        if (item is null || !HelpReadAccessPolicy.CanReadFeedback(actor, entity.ToSnapshotForRead(), item)) return null;
        return new HelpFeedbackResponseDto
        {
            FeedbackId = item.FeedbackId, RequestId = item.RequestId, Stars = item.Stars, Comment = item.Comment,
            CreatedAt = item.CreatedAt
        };
    }
}
