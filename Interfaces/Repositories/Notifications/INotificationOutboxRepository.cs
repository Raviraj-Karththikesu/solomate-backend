using Solo_Mate_backend.DTOs.Notifications;

namespace Solo_Mate_backend.Interfaces.Repositories.Notifications;

public interface INotificationOutboxRepository
{
    /// <summary>
    /// Atomically claim due work with a unique lease nonce.
    /// Expired leases may be reclaimed.
    /// </summary>
    Task<IReadOnlyList<NotificationEventDto>> ClaimDueEventsAsync(
        Guid leaseOwner,
        DateTime utcNow,
        DateTime leaseUntil,
        int limit,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Persist eligible recipient notifications,
    /// initial delivery attempts or suppression records,
    /// and mark the outbox processed in one transaction.
    /// Recheck eligibility and the current unexpired lease.
    /// Enforce unique EventId and RecipientUserId.
    /// False means the lease is no longer valid.
    /// </summary>
    Task<bool> CommitProcessedEventAsync(
        Guid eventId,
        Guid leaseOwner,
        IReadOnlyCollection<Guid> eligibleRecipientIds,
        DateTime utcNow,
        CancellationToken cancellationToken = default);

    Task<bool> QuarantineAsync(
        Guid eventId,
        Guid leaseOwner,
        string failureCode,
        DateTime utcNow,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Schedule a bounded processing retry or quarantine
    /// when the processing retry budget is exhausted.
    /// </summary>
    Task<bool> RecordProcessingFailureAsync(
        Guid eventId,
        Guid leaseOwner,
        string failureCode,
        DateTime utcNow,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Proposed renewal support for long-running event processing.
    /// Atomically renew only the same live Processing claim.
    /// Never renew processed, quarantined or expired claims.
    /// </summary>
    Task<bool> TryRenewLeaseAsync(
        Guid eventId,
        Guid leaseOwner,
        DateTime utcNow,
        DateTime newLeaseUntil,
        CancellationToken cancellationToken = default);
}