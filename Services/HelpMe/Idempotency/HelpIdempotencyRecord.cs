namespace Solo_Mate_backend.Services.HelpMe.Idempotency;

/// <summary>
/// Logical committed-operation record.
/// Not an EF Core entity or a database table.
/// </summary>
public sealed record HelpIdempotencyRecord
{
    public required Guid ActorUserId { get; init; }

    public required string OperationName { get; init; }

    public required string IdempotencyKey { get; init; }

    public required string PayloadFingerprint { get; init; }

    public required Guid ResultResourceId { get; init; }

    public required bool IsCommitted { get; init; }

    public required DateTimeOffset RecordedAt { get; init; }
}
