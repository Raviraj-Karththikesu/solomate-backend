using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using Solo_Mate_backend.DTOs.Notifications;
using Solo_Mate_backend.Exceptions;
using Solo_Mate_backend.Interfaces.Repositories.Notifications;
using Solo_Mate_backend.Interfaces.Services.Notifications;
using Solo_Mate_backend.Repositories.Notifications;
using Solo_Mate_backend.Services.Notifications.Policies;
using Solo_Mate_backend.Services.Notifications.Validation;

namespace Solo_Mate_backend.Services.Notifications.Application;

/// <summary>Stable public failure for a stale preference save (Task 07: 409 on stale version).</summary>
public sealed class NotificationConflictException(string code) : Exception(code)
{
    public string Code { get; } = code;
}

public sealed class NotificationService(
    NotificationAccountPolicy account,
    NotificationAccessPolicy access,
    INotificationRepository notifications,
    INotificationBoundaryService boundaries,
    TimeProvider clock) : INotificationService
{
    public async Task<NotificationPage> GetNotificationsAsync(Guid userId, Guid sessionId, NotificationQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        NotificationQueryValidator.ValidateQuery(userId, sessionId, query);
        await account.ValidateAccessAsync(userId, sessionId, cancellationToken);
        var now = clock.GetUtcNow().UtcDateTime;

        // The public cursor is signed and bound to user + filter; the repository only sees a position.
        string? position = null;
        if (!string.IsNullOrEmpty(query.Cursor))
        {
            var (createdAt, id) = boundaries.ValidatePagingCursor(userId, query.Filter, query.Cursor, now);
            position = NotificationTime.Position(new DateTimeOffset(createdAt, TimeSpan.Zero), id);
        }

        var page = await notifications.GetPageAsync(userId, new NotificationQuery
        {
            Filter = query.Filter, Cursor = position, Limit = query.Limit
        }, cancellationToken);

        string? next = null;
        if (page.NextCursor is not null)
        {
            var (createdAt, id) = NotificationTime.ParsePosition(page.NextCursor);
            next = boundaries.CreatePagingCursor(userId, query.Filter, createdAt.UtcDateTime, id, now);
        }

        string? boundary = null;
        if (page.ReadAllBoundary is not null)
        {
            var (createdAt, id) = NotificationTime.ParsePosition(page.ReadAllBoundary);
            // Per-user CreatedAt may run a few ticks ahead of the clock (strictly increasing
            // sequence); the boundary is issued no earlier than the snapshot it captures.
            var issuedAt = createdAt.UtcDateTime > now ? createdAt.UtcDateTime : now;
            boundary = boundaries.CreateReadAllBoundary(new NotificationReadBoundaryDto
            {
                UserId = userId, BoundaryCreatedAt = createdAt.UtcDateTime, BoundaryNotificationId = id,
                IssuedAt = issuedAt, ExpiresAt = issuedAt.AddDays(7)
            });
        }

        return new NotificationPage
        {
            Items = page.Items, NextCursor = next, ReadAllBoundary = boundary, UnreadCount = page.UnreadCount
        };
    }

    public async Task MarkReadAsync(Guid userId, Guid sessionId, Guid notificationId, CancellationToken cancellationToken = default)
    {
        // Ownership check first: a missing or foreign notification is 404 with no mutation.
        await access.GetOwnedTargetAsync(userId, sessionId, notificationId, cancellationToken);
        if (!await notifications.MarkReadAsync(userId, notificationId, cancellationToken))
            throw new NotFoundException("Notification not found.");
    }

    public async Task MarkAllReadAsync(Guid userId, Guid sessionId, ReadAllRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        NotificationReadValidator.ValidateReadAll(userId, sessionId, request);
        await account.ValidateAccessAsync(userId, sessionId, cancellationToken);
        var verified = boundaries.ValidateReadAllBoundary(userId, request.ReadAllBoundary, clock.GetUtcNow().UtcDateTime);
        await notifications.MarkAllReadAsync(userId, verified, cancellationToken);
    }

    public Task<TargetResolutionDto> ResolveTargetAsync(Guid userId, Guid sessionId, Guid notificationId,
        CancellationToken cancellationToken = default) =>
        access.ResolveTargetAsync(userId, sessionId, notificationId, cancellationToken);
}

public sealed class NotificationPreferenceService(
    NotificationAccountPolicy account,
    INotificationPreferenceRepository preferences) : INotificationPreferenceService
{
    public async Task<NotificationPreferenceDto> GetPreferencesAsync(Guid userId, Guid sessionId,
        CancellationToken cancellationToken = default)
    {
        await account.ValidateAccessAsync(userId, sessionId, cancellationToken);
        // No saved row means no push consent yet: report the effective state (all off, Version 0).
        return await preferences.GetAsync(userId, cancellationToken) ?? new NotificationPreferenceDto { Version = 0 };
    }

    public async Task<NotificationPreferenceDto> UpdatePreferencesAsync(Guid userId, Guid sessionId,
        UpdateNotificationPreferenceRequest request, CancellationToken cancellationToken = default)
    {
        NotificationPreferenceValidator.ValidateUpdate(userId, sessionId, request);
        await account.ValidateAccessAsync(userId, sessionId, cancellationToken);
        return await preferences.TryUpdateAsync(userId, request, cancellationToken)
            ?? throw new NotificationConflictException("PREFERENCE_VERSION_CONFLICT");
    }
}

public sealed class DeviceRegistrationService(
    DeviceRegistrationPolicy policy,
    IDeviceRegistrationRepository devices) : IDeviceRegistrationService
{
    public async Task<DeviceRegistrationResponse> RegisterAsync(Guid userId, Guid sessionId, string installationId,
        DeviceRegistrationRequest request, CancellationToken cancellationToken = default)
    {
        await policy.ValidateRegistrationAsync(userId, sessionId, installationId, request, cancellationToken);
        return await devices.RegisterAsync(userId, sessionId, installationId, request, cancellationToken);
    }

    public async Task DeactivateAsync(Guid userId, Guid sessionId, string installationId, CancellationToken cancellationToken = default)
    {
        await policy.ValidateDeactivationAsync(userId, sessionId, installationId, cancellationToken);
        await devices.DeactivateAsync(userId, sessionId, installationId, cancellationToken);
    }

    public async Task RevokeSessionAsync(Guid userId, Guid sessionId, CancellationToken cancellationToken = default)
    {
        NotificationValidator.ValidateAccount(userId, sessionId);
        // Logout path: the session may already be revoked, so no active-session requirement here.
        await devices.RevokeSessionRegistrationsAsync(userId, sessionId, cancellationToken);
    }
}

/// <summary>
/// Outbox → inbox (Task 07 section 07 steps 2-6): lease, validate, create one
/// Notification per (event, recipient) plus initial attempts or a suppression
/// record, and mark the event processed in one lease-guarded transaction.
/// </summary>
public sealed class NotificationEventService(
    INotificationOutboxRepository outbox,
    NotificationEventPolicy events,
    TimeProvider clock,
    ILogger<NotificationEventService> logger) : INotificationEventService
{
    public async Task<int> ProcessDueEventsAsync(int limit, CancellationToken cancellationToken = default)
    {
        if (limit <= 0) throw new ArgumentOutOfRangeException(nameof(limit));
        var leaseOwner = Guid.NewGuid();
        var now = clock.GetUtcNow().UtcDateTime;
        var claimed = await outbox.ClaimDueEventsAsync(leaseOwner, now, NotificationLeasePolicy.CalculateLeaseUntil(now), limit,
            cancellationToken);

        var processed = 0;
        foreach (var item in claimed)
        {
            cancellationToken.ThrowIfCancellationRequested();
            IReadOnlyList<Guid> recipients;
            try
            {
                recipients = await events.GetEligibleRecipientsAsync(item, cancellationToken);
            }
            catch (ValidationException)
            {
                // Invalid producer data creates no notifications (section 15).
                await outbox.QuarantineAsync(item.EventId, leaseOwner, "INVALID_EVENT", clock.GetUtcNow().UtcDateTime, cancellationToken);
                continue;
            }

            try
            {
                if (await outbox.CommitProcessedEventAsync(item.EventId, leaseOwner, recipients, clock.GetUtcNow().UtcDateTime,
                        cancellationToken))
                    processed++;
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogWarning("Notification event processing failed: {Error}", exception.GetType().Name);
                await outbox.RecordProcessingFailureAsync(item.EventId, leaseOwner, "PROCESSING_FAILED",
                    clock.GetUtcNow().UtcDateTime, cancellationToken);
            }
        }
        return processed;
    }
}

/// <summary>
/// Sends due attempts (section 17). Never holds a database transaction across the network
/// call; every update requires the live claim nonce. Does nothing unless an approved push
/// provider is configured.
/// </summary>
public sealed class NotificationDeliveryService(
    INotificationDeliveryRepository deliveries,
    INotificationRepository notifications,
    INotificationPreferenceRepository preferences,
    INotificationTargetRepository targets,
    IDeviceRegistrationRepository devices,
    NotificationDeliveryPolicy policy,
    IPushNotificationSender sender,
    TimeProvider clock,
    ILogger<NotificationDeliveryService> logger) : INotificationDeliveryService
{
    public async Task<int> ProcessDueAttemptsAsync(int limit, CancellationToken cancellationToken = default)
    {
        if (limit <= 0) throw new ArgumentOutOfRangeException(nameof(limit));
        if (!sender.IsConfigured) return 0;   // pending attempts wait (and expire) rather than fail blindly

        var leaseOwner = Guid.NewGuid();
        var now = clock.GetUtcNow().UtcDateTime;
        var claimed = await deliveries.ClaimDueAttemptsAsync(leaseOwner, now, NotificationLeasePolicy.CalculateLeaseUntil(now),
            limit, cancellationToken);
        var finished = 0;
        foreach (var attempt in claimed)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (await ProcessAsync(attempt, leaseOwner, cancellationToken)) finished++;
        }
        return finished;
    }

    private async Task<bool> ProcessAsync(NotificationDeliveryDto attempt, Guid leaseOwner, CancellationToken cancellationToken)
    {
        var generation = attempt.RegistrationGeneration ?? Guid.Empty;
        var now = clock.GetUtcNow().UtcDateTime;
        var target = await notifications.GetOwnedTargetAsync(attempt.RecipientUserId, attempt.NotificationId, cancellationToken);
        if (target is null)
            return await deliveries.FinalizeAttemptAsync(attempt.DeliveryLogId, leaseOwner, generation,
                NotificationDeliveryStatus.Suppressed, "TARGET_MISSING", null, now, null, cancellationToken);
        if (now >= target.ExpiresAt)
            return await deliveries.FinalizeAttemptAsync(attempt.DeliveryLogId, leaseOwner, generation,
                NotificationDeliveryStatus.Expired, "PUSH_EXPIRED", null, now, null, cancellationToken);

        // Recheck registration, session, preferences and live target before every send (FR13-FR15).
        var preference = await preferences.GetAsync(attempt.RecipientUserId, cancellationToken);
        var allowed = await policy.CanDispatchAsync(attempt, target, leaseOwner, now, cancellationToken) &&
                      preference is not null && NotificationPreferencePolicy.IsPushEnabled(preference, target.EventType) &&
                      await targets.IsPushTargetCurrentAsync(attempt.RecipientUserId, target.EventType, target.TargetType,
                          target.TargetId, cancellationToken);
        var token = allowed ? await deliveries.GetAuthorizedPushTokenAsync(attempt.DeliveryLogId, leaseOwner, now, cancellationToken) : null;
        if (token is null)
            return await deliveries.FinalizeAttemptAsync(attempt.DeliveryLogId, leaseOwner, generation,
                NotificationDeliveryStatus.Suppressed, "NOT_ELIGIBLE", null, now, null, cancellationToken);

        PushSendResult result;
        try
        {
            result = await sender.SendAsync(token, new PushMessage(attempt.NotificationId,
                NotificationContentPolicy.CategoryFor(target.EventType), NotificationContentPolicy.SummaryFor(target.EventType)),
                cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            // Unknown transport failure: treat as a timeout (may duplicate; stable tag reduces visible duplicates).
            logger.LogWarning("Push send failed: {Error}", exception.GetType().Name);
            result = PushSendResult.Failure("TIMEOUT");
        }

        now = clock.GetUtcNow().UtcDateTime;
        if (result.Accepted)
            return await deliveries.FinalizeAttemptAsync(attempt.DeliveryLogId, leaseOwner, generation,
                NotificationDeliveryStatus.ProviderAccepted, null, result.ProviderMessageId, now, null, cancellationToken);

        var decision = NotificationRetryPolicy.Decide(attempt.AttemptNo, result.ErrorCode ?? "PROVIDER_FAILURE", now,
            target.ExpiresAt, RandomNumberGenerator.GetInt32(0, 2001) / 10000.0, result.RetryAfterUtc, result.ConfirmedInvalidToken);
        if (decision.DeactivateRegistration && attempt.DeviceTokenId is Guid deviceTokenId)
            await devices.DeactivateGenerationAsync(deviceTokenId, generation, cancellationToken);
        if (decision.RequiresOperatorReview)
            logger.LogError("Push provider rejected configuration or payload: {Code}", decision.ErrorCode);
        return await deliveries.FinalizeAttemptAsync(attempt.DeliveryLogId, leaseOwner, generation, decision.FinalStatus,
            decision.ErrorCode, null, now, decision.NextAttemptAt, cancellationToken);
    }

    public Task<int> RecoverExpiredLeasesAsync(CancellationToken cancellationToken = default) =>
        deliveries.RecoverExpiredLeasesAsync(clock.GetUtcNow().UtcDateTime, cancellationToken);
}

/// <summary>Fail-closed transport until FCM credentials are approved (no billing, no fake sends).</summary>
public sealed class UnconfiguredPushNotificationSender : IPushNotificationSender
{
    public bool IsConfigured => false;

    public Task<PushSendResult> SendAsync(string deviceToken, PushMessage message, CancellationToken cancellationToken) =>
        throw new InvalidOperationException("No approved push provider is configured.");
}
