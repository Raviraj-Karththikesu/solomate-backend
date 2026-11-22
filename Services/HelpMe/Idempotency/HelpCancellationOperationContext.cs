using Solo_Mate_backend.Services.HelpMe.Cancellation;

namespace Solo_Mate_backend.Services.HelpMe.Idempotency;

/// <summary>
/// Trusted internal operation context for HelpMe cancellation.
///
/// This contract does not represent a database entity,
/// persisted mutation record or committed transaction.
///
/// Current actor and resource authorization must be
/// independently verified before execution or replay.
/// </summary>
public sealed class HelpCancellationOperationContext
{
    public Guid ActorUserId { get; }

    public string OperationName { get; }

    public Guid ResourceId { get; }

    public string IdempotencyKey { get; }

    public string ExpectedVersion { get; }

    public string PayloadFingerprint { get; }

    public HelpCancellationAction Action { get; }

    public string? Reason { get; }

    internal HelpCancellationOperationContext(
        Guid actorUserId,
        string operationName,
        Guid resourceId,
        string idempotencyKey,
        string expectedVersion,
        string payloadFingerprint,
        HelpCancellationAction action,
        string? reason)
    {
        ActorUserId = actorUserId;
        OperationName = operationName;
        ResourceId = resourceId;
        IdempotencyKey = idempotencyKey;
        ExpectedVersion = expectedVersion;
        PayloadFingerprint = payloadFingerprint;
        Action = action;
        Reason = reason;
    }
}
