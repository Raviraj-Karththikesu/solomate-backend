namespace Solo_Mate_backend.Models;

/// <summary>
/// Immutable committed operation result.
/// Must be persisted atomically with the business mutation.
/// </summary>
public class IdempotencyOperation
{
    public Guid ActorUserId { get; init; }

    public string OperationName { get; init; } = string.Empty;

    public string IdempotencyKey { get; init; } = string.Empty;

    public byte[] RequestHash { get; init; }
        = Array.Empty<byte>();

    public Guid ResultResourceId { get; init; }

    public string ResultJson { get; init; } = string.Empty;

    public DateTimeOffset CreatedAt { get; init; }
}
