using Solo_Mate_backend.Services.HelpMe.Notifications;

namespace Solo_Mate_backend.Interfaces.Services.HelpMe;

/// <summary>
/// Proposed adapter to the centralized notification outbox.
/// No independent HelpMe notification table is authorized.
/// </summary>
public interface IHelpNotificationOutbox
{
    /// <summary>
    /// Enqueue a validated event within the same transaction
    /// as the associated HelpMe business state change.
    ///
    /// Identical previously recorded logical events must not
    /// create duplicate outbox records.
    ///
    /// Conflicting payloads for an existing deduplication key
    /// must be rejected.
    ///
    /// This method must not perform external notification
    /// delivery or independently commit the transaction.
    /// </summary>
    Task EnqueueAsync(
        HelpNotificationEvent notificationEvent,
        CancellationToken cancellationToken);
}
