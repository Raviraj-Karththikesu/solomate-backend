using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Interfaces.Repositories.HelpMe;
using Solo_Mate_backend.Repositories.HelpMe;
using Solo_Mate_backend.Services.HelpMe.Authorization;
using Solo_Mate_backend.Services.HelpMe.Configuration;
using Solo_Mate_backend.Services.HelpMe.Idempotency;
using Solo_Mate_backend.Services.HelpMe.Transactions;
using Solo_Mate_backend.Services.HelpMe.Validation;

namespace Solo_Mate_backend.Services.HelpMe.Application;

/// <summary>Approved HelpMe runtime settings. Built once at registration; never defaulted silently.</summary>
public sealed class HelpMeModuleOptions
{
    // IdempotencyOperations.IdempotencyKey is nvarchar(128).
    public const int MaximumIdempotencyKeyLength = 128;
    // HelpRequests.LocationLabel is nvarchar(100).
    public const int MaximumLocationLabelLength = 100;

    public HelpMeModuleOptions(IReadOnlyList<string> categories, IReadOnlyList<string> urgencies,
        HelpMeMatchingOptions matching, bool notificationProducerEnabled)
    {
        Categories = categories;
        Urgencies = urgencies;
        Matching = matching;
        NotificationProducerEnabled = notificationProducerEnabled;
        Validation = new HelpValidationOptions(categories, urgencies,
            HelpApprovedValidationLimits.MaximumDescriptionLength, MaximumLocationLabelLength,
            HelpApprovedValidationLimits.MaximumCancellationReasonLength,
            HelpApprovedValidationLimits.MaximumFeedbackCommentLength, MaximumIdempotencyKeyLength,
            matching.LocationFreshness);
    }

    public IReadOnlyList<string> Categories { get; }
    public IReadOnlyList<string> Urgencies { get; }
    public HelpMeMatchingOptions Matching { get; }
    public HelpValidationOptions Validation { get; }
    public bool NotificationProducerEnabled { get; }
}

/// <summary>Business failure with a stable public code; mapped to problem+json by the controller filter.</summary>
public sealed class HelpMeOperationException : Exception
{
    private static readonly Dictionary<string, int> Statuses = new(StringComparer.Ordinal)
    {
        ["VALIDATION_FAILED"] = 400, ["ROUTE_BODY_MISMATCH"] = 400,
        ["AUTHENTICATION_REQUIRED"] = 401,
        ["ACCOUNT_NOT_ELIGIBLE"] = 403, ["HELP_NOT_PERMITTED"] = 403,
        ["NOT_FOUND"] = 404,
        ["INVALID_STATE"] = 409, ["VERSION_CONFLICT"] = 409, ["CONCURRENCY_CONFLICT"] = 409,
        ["IDEMPOTENCY_KEY_REUSED"] = 409, ["OPERATION_IN_PROGRESS"] = 409,
        ["ACTIVE_REQUEST_EXISTS"] = 409, ["ACTIVE_ASSIGNMENT_EXISTS"] = 409,
        ["HELP_REQUEST_ALREADY_ASSIGNED"] = 409, ["HELPER_NOT_ELIGIBLE"] = 409,
        ["FEEDBACK_ALREADY_SUBMITTED"] = 409, ["ACTIVE_ASSISTANCE_CANCELLATION"] = 409,
        ["PREFERENCES_NOT_INITIALIZED"] = 409, ["HELPING_MODE_DISABLED"] = 409,
        ["OFFER_EXPIRED"] = 410,
        ["TRACKING_TOO_FREQUENT"] = 429,
        ["EMERGENCY_DIRECTORY_UNAVAILABLE"] = 503
    };

    public HelpMeOperationException(string code, IReadOnlyDictionary<string, string>? errors = null)
        : base(code)
    {
        Code = Statuses.ContainsKey(code) ? code : "INVALID_STATE";
        StatusCode = Statuses[Code];
        Errors = errors;
    }

    public string Code { get; }
    public int StatusCode { get; }
    public IReadOnlyDictionary<string, string>? Errors { get; }

    public static HelpMeOperationException Validation(IEnumerable<HelpValidationError> errors) =>
        new("VALIDATION_FAILED", errors.GroupBy(e => e.Field).ToDictionary(g => g.Key, g => g.First().Code));

    public static string CodeFor(HelpAuthorizationFailure failure) => failure switch
    {
        HelpAuthorizationFailure.AuthenticationRequired => "AUTHENTICATION_REQUIRED",
        HelpAuthorizationFailure.InvalidIdentity or HelpAuthorizationFailure.TravelerRoleRequired or
            HelpAuthorizationFailure.InactiveAccount or HelpAuthorizationFailure.AccountRestricted => "ACCOUNT_NOT_ELIGIBLE",
        // Non-disclosure: another user's resource is indistinguishable from a missing one.
        HelpAuthorizationFailure.OwnershipRequired or HelpAuthorizationFailure.AssignedHelperRequired or
            HelpAuthorizationFailure.OfferRecipientRequired => "NOT_FOUND",
        HelpAuthorizationFailure.BlockRelationshipExists => "HELP_NOT_PERMITTED",
        HelpAuthorizationFailure.ActiveCancellationApprovalRequired => "ACTIVE_ASSISTANCE_CANCELLATION",
        HelpAuthorizationFailure.HelperNotEligible => "HELPER_NOT_ELIGIBLE",
        HelpAuthorizationFailure.OfferExpired => "OFFER_EXPIRED",
        HelpAuthorizationFailure.ExistingAssignment => "HELP_REQUEST_ALREADY_ASSIGNED",
        HelpAuthorizationFailure.FeedbackAlreadyExists => "FEEDBACK_ALREADY_SUBMITTED",
        _ => "INVALID_STATE"
    };
}

internal static class HelpMeFingerprint
{
    public static string Create(string operation, Guid actor, Guid resource, params (string Name, object? Value)[] fields)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            writer.WriteString("contractVersion", "helpme-operation-v1");
            writer.WriteString("operation", operation);
            writer.WriteString("actor", actor.ToString("D"));
            writer.WriteString("resource", resource.ToString("D"));
            foreach (var (name, value) in fields)
            {
                writer.WritePropertyName(name);
                JsonSerializer.Serialize(writer, value);
            }
            writer.WriteEndObject();
        }
        return Convert.ToHexString(SHA256.HashData(stream.ToArray())).ToLowerInvariant();
    }
}

/// <summary>
/// Shared HelpMe use-case plumbing: actor resolution, clock, and the
/// idempotent transactional executor. Services stay thin and policy-driven.
/// </summary>
public sealed class HelpMeOperationRunner(
    IHelpMeUnitOfWork unitOfWork,
    IHelpIdempotencyRepository idempotency,
    IHelpMeLifecycleRepository lifecycle,
    TimeProvider clock)
{
    public DateTimeOffset Now() => clock.GetUtcNow().ToUniversalTime();

    public async Task<HelpActorContext> GetActorAsync(Guid userId, CancellationToken cancellationToken)
    {
        if (userId == Guid.Empty) throw new HelpMeOperationException("AUTHENTICATION_REQUIRED");
        var actor = await lifecycle.GetActorAsync(userId, cancellationToken);
        var context = new HelpActorContext
        {
            UserId = userId, IsAuthenticated = true, IsTraveler = actor.Exists && actor.IsTraveler,
            IsAccountActive = actor.Exists && actor.IsActive, IsRestricted = actor.IsRestricted
        };
        var result = HelpAuthorizationPolicy.ValidateActor(context);
        if (!result.IsAuthorized) throw new HelpMeOperationException(HelpMeOperationException.CodeFor(result.Failure));
        return context;
    }

    /// <summary>
    /// Runs one mutation exactly once per (actor, operation, key). A committed
    /// replay with the same payload returns the original resource id without
    /// mutating; a different payload is rejected (409).
    /// </summary>
    public async Task<HelpTransactionResult<Guid>> RunAsync(HelpActorContext actor, string operation, string key,
        string fingerprint, string uniqueViolationCode,
        Func<DateTimeOffset, CancellationToken, Task<HelpTransactionResult<Guid>>> mutation,
        CancellationToken cancellationToken)
    {
        var replay = new HelpIdempotencyReplayContext
        {
            Actor = actor, OperationName = operation, IdempotencyKey = key, PayloadFingerprint = fingerprint,
            CanAccessCommittedResult = true, MaximumKeyLength = HelpMeModuleOptions.MaximumIdempotencyKeyLength
        };

        try
        {
            return await unitOfWork.ExecuteInTransactionAsync(async ct =>
            {
                var existing = await idempotency.FindAsync(actor.UserId, operation, key, ct);
                switch (HelpIdempotencyReplayPolicy.Evaluate(replay, existing))
                {
                    case HelpIdempotencyReplayDecision.ReplayCommittedResult:
                        return HelpTransactionResult<Guid>.Commit(existing!.ResultResourceId);
                    case HelpIdempotencyReplayDecision.PayloadConflict:
                        return HelpTransactionResult<Guid>.Rollback("IDEMPOTENCY_KEY_REUSED");
                    case HelpIdempotencyReplayDecision.UncommittedOperation:
                        return HelpTransactionResult<Guid>.Rollback("OPERATION_IN_PROGRESS");
                    case HelpIdempotencyReplayDecision.NewOperation:
                        break;
                    default:
                        return HelpTransactionResult<Guid>.Rollback("VALIDATION_FAILED");
                }

                var now = Now();
                var result = await mutation(now, ct);
                if (result.ShouldCommit)
                {
                    idempotency.Add(new HelpIdempotencyRecord
                    {
                        ActorUserId = actor.UserId, OperationName = operation, IdempotencyKey = key,
                        PayloadFingerprint = fingerprint, ResultResourceId = result.Value, IsCommitted = true,
                        RecordedAt = now
                    });
                }
                return result;
            }, cancellationToken);
        }
        catch (DbUpdateException exception) when (HelpMeUnitOfWork.IsUniqueViolation(exception))
        {
            // A concurrent identical retry may have committed first: replay it.
            var existing = await idempotency.FindAsync(actor.UserId, operation, key, cancellationToken);
            return HelpIdempotencyReplayPolicy.Evaluate(replay, existing) switch
            {
                HelpIdempotencyReplayDecision.ReplayCommittedResult => HelpTransactionResult<Guid>.Commit(existing!.ResultResourceId),
                HelpIdempotencyReplayDecision.PayloadConflict => HelpTransactionResult<Guid>.Rollback("IDEMPOTENCY_KEY_REUSED"),
                _ => HelpTransactionResult<Guid>.Rollback(uniqueViolationCode)
            };
        }
        catch (Exception exception) when (HelpMeUnitOfWork.IsSerializationFailure(exception))
        {
            return HelpTransactionResult<Guid>.Rollback("CONCURRENCY_CONFLICT");
        }
    }

    public async Task<Guid> ExecuteAsync(HelpActorContext actor, string operation, string key, string fingerprint,
        string uniqueViolationCode, Func<DateTimeOffset, CancellationToken, Task<HelpTransactionResult<Guid>>> mutation,
        CancellationToken cancellationToken)
    {
        var result = await RunAsync(actor, operation, key, fingerprint, uniqueViolationCode, mutation, cancellationToken);
        if (!result.ShouldCommit) throw new HelpMeOperationException(result.FailureCode!);
        return result.Value;
    }

    public static HelpTransactionResult<Guid> Fail(string code) => HelpTransactionResult<Guid>.Rollback(code);

    public static HelpTransactionResult<Guid> Fail(HelpAuthorizationResult result) =>
        HelpTransactionResult<Guid>.Rollback(HelpMeOperationException.CodeFor(result.Failure));

    public static HelpTransactionResult<Guid> Done(Guid id) => HelpTransactionResult<Guid>.Commit(id);

    public static void ThrowIfInvalid(HelpValidationResult validation)
    {
        if (!validation.IsValid) throw HelpMeOperationException.Validation(validation.Errors);
    }
}
