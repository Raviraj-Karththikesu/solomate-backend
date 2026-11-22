using Solo_Mate_backend.DTOs.Notifications;

namespace Solo_Mate_backend.Interfaces.Repositories.Notifications;

public interface INotificationDeliveryRepository
{
    Task<IReadOnlyList<NotificationDeliveryDto>> ClaimDueAttemptsAsync(
        Guid leaseOwner,
        DateTime utcNow,
        DateTime leaseUntil,
        int limit,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Recheck authorization, preferences, target,
    /// session, generation, expiry and lease before send.
    /// </summary>
    Task<bool> CanSendAttemptAsync(
        Guid deliveryLogId,
        Guid leaseOwner,
        DateTime utcNow,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Resolve a protected provider token only after
    /// revalidating the claimed attempt and registration.
    /// Never return tokens through public APIs or logs.
    /// </summary>
    Task<string?> GetAuthorizedPushTokenAsync(
        Guid deliveryLogId,
        Guid leaseOwner,
        DateTime utcNow,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Finalize the current attempt and, if eligible,
    /// create exactly one successor in the same transaction.
    /// Enforce lease, registration generation, terminal
    /// state, expiry and maximum four send attempts.
    /// </summary>
    Task<bool> FinalizeAttemptAsync(
        Guid deliveryLogId,
        Guid leaseOwner,
        Guid registrationGeneration,
        string finalStatus,
        string? errorCode,
        string? providerMessageId,
        DateTime utcNow,
        DateTime? nextAttemptAt,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Recover expired Sending leases as UnknownOutcome.
    /// Create at most one eligible successor atomically.
    /// Never rewrite terminal attempts.
    /// </summary>
    Task<int> RecoverExpiredLeasesAsync(
        DateTime utcNow,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Atomically renew only the current live Sending claim.
    /// Require the same lease nonce, unfinished attempt,
    /// and unchanged registration generation.
    /// Never renew expired or terminal claims.
    /// </summary>
    Task<bool> TryRenewLeaseAsync(
        Guid deliveryLogId,
        Guid leaseOwner,
        Guid registrationGeneration,
        DateTime utcNow,
        DateTime newLeaseUntil,
        CancellationToken cancellationToken = default);
}