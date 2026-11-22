using System.Security.Cryptography;
using System.Text.Json;
using Solo_Mate_backend.DTOs.HelpMe.Requests;
using Solo_Mate_backend.Services.HelpMe.Authorization;
using Solo_Mate_backend.Services.HelpMe.Cancellation;
using Solo_Mate_backend.Services.HelpMe.Validation;

namespace Solo_Mate_backend.Services.HelpMe.Idempotency;

/// <summary>
/// Creates validated, deterministic cancellation operation
/// contexts without performing database writes.
///
/// Operation names are internal HelpMe identifiers.
/// Shared persistence mapping remains subject to centralized
/// compatibility approval.
/// </summary>
public static class HelpCancellationOperationContextFactory
{
    public const string RequestCancellationOperation =
        "helpme.request.cancel";

    public const string AssignmentWithdrawalOperation =
        "helpme.assignment.withdraw";

    private const string FingerprintContractVersion =
        "helpme-cancellation-v1";

    public static HelpCancellationOperationContext
        CreateForRequesterCancellation(
            HelpActorContext actor,
            CancelHelpRequestDto request,
            int maximumIdempotencyKeyLength)
    {
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(request);

        ValidateActor(actor);

        var validator = new HelpCancellationValidator(
            HelpApprovedValidationLimits
                .MaximumCancellationReasonLength,
            maximumIdempotencyKeyLength);

        if (validator.Validate(request).Count != 0)
        {
            throw new ArgumentException(
                "Invalid requester cancellation input.",
                nameof(request));
        }

        return CreateCore(
            actor.UserId,
            RequestCancellationOperation,
            request.RequestId,
            request.IdempotencyKey,
            request.ExpectedVersion,
            HelpCancellationAction.RequesterCancellation,
            request.Reason);
    }

    public static HelpCancellationOperationContext
        CreateForHelperWithdrawal(
            HelpActorContext actor,
            WithdrawHelpAssignmentRequestDto request,
            int maximumIdempotencyKeyLength)
    {
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(request);

        ValidateActor(actor);

        var validator = new HelpCancellationValidator(
            HelpApprovedValidationLimits
                .MaximumCancellationReasonLength,
            maximumIdempotencyKeyLength);

        if (validator.Validate(request).Count != 0)
        {
            throw new ArgumentException(
                "Invalid helper withdrawal input.",
                nameof(request));
        }

        return CreateCore(
            actor.UserId,
            AssignmentWithdrawalOperation,
            request.AssignmentId,
            request.IdempotencyKey,
            request.ExpectedVersion,
            HelpCancellationAction.HelperWithdrawal,
            request.Reason);
    }

    private static void ValidateActor(HelpActorContext actor)
    {
        if (!HelpAuthorizationPolicy
                .ValidateActor(actor).IsAuthorized)
        {
            throw new UnauthorizedAccessException(
                "Invalid HelpMe operation actor.");
        }
    }

    private static HelpCancellationOperationContext CreateCore(
        Guid actorUserId,
        string operationName,
        Guid resourceId,
        string idempotencyKey,
        string expectedVersion,
        HelpCancellationAction action,
        string? reason)
    {
        if (!HelpApprovedValidationLimits
                .IsCancellationReasonValid(reason))
        {
            throw new ArgumentException(
                "Invalid cancellation reason.",
                nameof(reason));
        }

        var fingerprint = CreateFingerprint(
            actorUserId,
            operationName,
            resourceId,
            expectedVersion,
            action,
            reason);

        return new HelpCancellationOperationContext(
            actorUserId,
            operationName,
            resourceId,
            idempotencyKey,
            expectedVersion,
            fingerprint,
            action,
            reason);
    }

    private static string CreateFingerprint(
        Guid actorUserId,
        string operationName,
        Guid resourceId,
        string expectedVersion,
        HelpCancellationAction action,
        string? reason)
    {
        using var stream = new MemoryStream();

        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();

            writer.WriteString(
                "contractVersion",
                FingerprintContractVersion);

            writer.WriteString(
                "actorUserId",
                actorUserId.ToString("D"));

            writer.WriteString(
                "operationName",
                operationName);

            writer.WriteString(
                "resourceId",
                resourceId.ToString("D"));

            writer.WriteString(
                "expectedVersion",
                expectedVersion);

            writer.WriteNumber(
                "action",
                (int)action);

            if (reason is null)
            {
                writer.WriteNull("reason");
            }
            else
            {
                writer.WriteString("reason", reason);
            }

            writer.WriteEndObject();
            writer.Flush();
        }

        var hash = SHA256.HashData(stream.ToArray());

        return Convert.ToHexString(hash)
            .ToLowerInvariant();
    }
}
