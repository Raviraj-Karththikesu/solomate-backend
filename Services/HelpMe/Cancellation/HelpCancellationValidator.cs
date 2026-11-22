using Solo_Mate_backend.DTOs.HelpMe.Requests;
using Solo_Mate_backend.Services.HelpMe.Validation;

namespace Solo_Mate_backend.Services.HelpMe.Cancellation;

public sealed class HelpCancellationValidator
{
    private readonly int _maximumReasonLength;

    private readonly int _maximumIdempotencyKeyLength;

    public HelpCancellationValidator(
        int maximumReasonLength,
        int maximumIdempotencyKeyLength)
    {
        if (maximumReasonLength <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(maximumReasonLength));
        }

        if (maximumIdempotencyKeyLength <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(maximumIdempotencyKeyLength));
        }

        _maximumReasonLength = Math.Min(
            maximumReasonLength,
            HelpApprovedValidationLimits.MaximumCancellationReasonLength);

        _maximumIdempotencyKeyLength =
            maximumIdempotencyKeyLength;
    }

    public IReadOnlyDictionary<string, string> Validate(
        CancelHelpRequestDto request)
    {
        ArgumentNullException.ThrowIfNull(request);

        return ValidateCore(
            request.RequestId,
            nameof(request.RequestId),
            request.Reason,
            request.ExpectedVersion,
            request.IdempotencyKey);
    }

    public IReadOnlyDictionary<string, string> Validate(
        WithdrawHelpAssignmentRequestDto request)
    {
        ArgumentNullException.ThrowIfNull(request);

        return ValidateCore(
            request.AssignmentId,
            nameof(request.AssignmentId),
            request.Reason,
            request.ExpectedVersion,
            request.IdempotencyKey);
    }

    private IReadOnlyDictionary<string, string> ValidateCore(
        Guid resourceId,
        string resourceField,
        string? reason,
        string? expectedVersion,
        string? idempotencyKey)
    {
        var errors = new Dictionary<string, string>(
            StringComparer.Ordinal);

        if (resourceId == Guid.Empty)
        {
            errors[resourceField] = "INVALID_ID";
        }

        if (reason is not null)
        {
            if (reason.Length > _maximumReasonLength)
            {
                errors["Reason"] =
                    "MAXIMUM_LENGTH_EXCEEDED";
            }
            else if (ContainsInvalidControlCharacter(reason))
            {
                errors["Reason"] =
                    "INVALID_CONTROL_CHARACTER";
            }
        }

        if (!ConcurrencyVersionValidator.IsValid(
                expectedVersion))
        {
            errors["ExpectedVersion"] =
                "INVALID_CONCURRENCY_VERSION";
        }

        if (!IdempotencyKeyValidator.IsValid(
                idempotencyKey,
                _maximumIdempotencyKeyLength))
        {
            errors["IdempotencyKey"] =
                "INVALID_IDEMPOTENCY_KEY";
        }

        return new System.Collections.ObjectModel
            .ReadOnlyDictionary<string, string>(errors);
    }

    private static bool ContainsInvalidControlCharacter(
        string value)
    {
        return value.Any(character =>
            char.IsControl(character) &&
            character != '\r' &&
            character != '\n' &&
            character != '\t');
    }
}
