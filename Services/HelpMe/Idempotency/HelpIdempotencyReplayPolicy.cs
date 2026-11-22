using Solo_Mate_backend.Services.HelpMe.Authorization;
using Solo_Mate_backend.Services.HelpMe.Validation;

namespace Solo_Mate_backend.Services.HelpMe.Idempotency;

public static class HelpIdempotencyReplayPolicy
{
    public static HelpIdempotencyReplayDecision Evaluate(
        HelpIdempotencyReplayContext context,
        HelpIdempotencyRecord? existingRecord)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (!HelpAuthorizationPolicy
                .ValidateActor(context.Actor)
                .IsAuthorized)
        {
            return HelpIdempotencyReplayDecision.Denied;
        }

        if (string.IsNullOrWhiteSpace(context.OperationName) ||
            !IsValidFingerprint(context.PayloadFingerprint) ||
            !IdempotencyKeyValidator.IsValid(
                context.IdempotencyKey,
                context.MaximumKeyLength))
        {
            return HelpIdempotencyReplayDecision.Denied;
        }

        if (existingRecord is null)
        {
            // This decision does not authorize the
            // underlying business operation.

            return HelpIdempotencyReplayDecision.NewOperation;
        }

        // Check actor ownership before exposing
        // any information about an existing operation.

        if (existingRecord.ActorUserId !=
                context.Actor.UserId ||
            !string.Equals(
                existingRecord.OperationName,
                context.OperationName,
                StringComparison.Ordinal) ||
            !string.Equals(
                existingRecord.IdempotencyKey,
                context.IdempotencyKey,
                StringComparison.Ordinal))
        {
            return HelpIdempotencyReplayDecision.Denied;
        }

        if (!IsValidFingerprint(
                existingRecord.PayloadFingerprint) ||
            existingRecord.RecordedAt == default)
        {
            return HelpIdempotencyReplayDecision.InvalidRecord;
        }

        if (!existingRecord.IsCommitted)
        {
            return HelpIdempotencyReplayDecision
                .UncommittedOperation;
        }

        if (existingRecord.ResultResourceId == Guid.Empty)
        {
            return HelpIdempotencyReplayDecision.InvalidRecord;
        }

        // Current resource access must be reauthorized
        // before a committed result can be replayed.

        if (!context.CanAccessCommittedResult)
        {
            return HelpIdempotencyReplayDecision.Denied;
        }

        if (!string.Equals(
                existingRecord.PayloadFingerprint,
                context.PayloadFingerprint,
                StringComparison.Ordinal))
        {
            return HelpIdempotencyReplayDecision.PayloadConflict;
        }

        return HelpIdempotencyReplayDecision
            .ReplayCommittedResult;
    }

    private static bool IsValidFingerprint(string? value)
    {
        if (value is null || value.Length != 64)
        {
            return false;
        }

        foreach (var character in value)
        {
            if (!(character is >= '0' and <= '9' ||
                  character is >= 'a' and <= 'f'))
            {
                return false;
            }
        }

        return true;
    }
}
