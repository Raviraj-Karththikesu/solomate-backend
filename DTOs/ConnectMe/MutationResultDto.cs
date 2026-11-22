using System;

namespace Solo_Mate_backend.DTOs.ConnectMe;

public sealed class MutationResultDto
{
    public Guid OperationId { get; init; }

    public Guid ConnectionId { get; init; }

    public Guid? MessageId { get; init; }

    public required string OperationType { get; init; }

    public long? CutoffSequence { get; init; }

    public DateTime CompletedAt { get; init; }

    public byte[]? MessageVersion { get; init; }

    public byte[]? PreferenceVersion { get; init; }
}