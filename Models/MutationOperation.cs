namespace Solo_Mate_backend.Models;

public class MutationOperation
{
    public Guid UserId { get; init; }

    public Guid OperationId { get; init; }

    public string OperationType { get; init; } = string.Empty;

    public Guid ConnectionId { get; init; }

    public Guid? TargetMessageId { get; init; }

    public byte[] RequestHash { get; init; } = Array.Empty<byte>();

    public long? FixedCutoffSequence { get; init; }

    public string ResultJson { get; init; } = string.Empty;

    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
}
