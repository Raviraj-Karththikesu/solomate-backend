using Solo_Mate_backend.Services.HelpMe.Authorization;

namespace Solo_Mate_backend.Services.HelpMe.Idempotency;

public sealed record HelpIdempotencyReplayContext
{
    public required HelpActorContext Actor { get; init; }

    public required string OperationName { get; init; }

    public required string IdempotencyKey { get; init; }

    public required string PayloadFingerprint { get; init; }

    public required bool CanAccessCommittedResult { get; init; }

    public required int MaximumKeyLength { get; init; }
}
