using Solo_Mate_backend.DTOs.HelpMe.Requests;
using Solo_Mate_backend.Services.HelpMe.Lifecycle;
using Solo_Mate_backend.Services.HelpMe.Location;

namespace Solo_Mate_backend.Services.HelpMe.Validation;

public sealed class HelpRequestValidator
{
    private readonly HelpValidationOptions _options;

    public HelpRequestValidator(
        HelpValidationOptions options)
    {
        _options = options ??
            throw new ArgumentNullException(
                nameof(options));
    }

    public HelpValidationResult Validate(
        CreateHelpRequestDto request,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(request);

        var errors = NewErrors();

        if (!_options.IsAllowedCategory(
                request.CategoryCode))
        {
            Add(
                errors,
                nameof(request.CategoryCode),
                "INVALID_CATEGORY");
        }

        if (!_options.IsAllowedUrgency(
                request.Urgency))
        {
            Add(
                errors,
                nameof(request.Urgency),
                "INVALID_URGENCY");
        }

        ValidateText(
            errors,
            nameof(request.Details),
            request.Details,
            _options.MaximumDetailsLength,
            required: true);

        ValidateText(
            errors,
            nameof(request.LocationLabel),
            request.LocationLabel,
            _options.MaximumLocationLabelLength,
            required: false);

        ValidateLocation(
            errors,
            request.Latitude,
            request.Longitude,
            request.LocationCapturedAt,
            request.LocationSharingConsent,
            now);

        ValidateKey(errors, request.IdempotencyKey);

        return new HelpValidationResult(errors);
    }

    public HelpValidationResult Validate(
        DiscoverHelpersRequestDto request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var errors = NewErrors();

        ValidateId(
            errors,
            nameof(request.RequestId),
            request.RequestId);

        return new HelpValidationResult(errors);
    }

    public HelpValidationResult Validate(
        RespondToHelpOfferRequestDto request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var errors = NewErrors();

        ValidateId(
            errors,
            nameof(request.OfferId),
            request.OfferId);

        ValidateVersion(
            errors,
            request.ExpectedVersion);

        ValidateKey(errors, request.IdempotencyKey);

        return new HelpValidationResult(errors);
    }

    public HelpValidationResult Validate(
        CancelHelpRequestDto request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var errors = NewErrors();

        ValidateId(
            errors,
            nameof(request.RequestId),
            request.RequestId);

        ValidateText(
            errors,
            nameof(request.Reason),
            request.Reason,
            _options.MaximumCancellationReasonLength,
            required: false);

        ValidateVersion(
            errors,
            request.ExpectedVersion);

        ValidateKey(errors, request.IdempotencyKey);

        return new HelpValidationResult(errors);
    }

    public HelpValidationResult Validate(
        UpdateAssignmentProgressRequestDto request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var errors = NewErrors();

        ValidateId(
            errors,
            nameof(request.AssignmentId),
            request.AssignmentId);

        if (request.NewStatus is not
            (AssignmentStatus.OnTheWay or
             AssignmentStatus.Arrived))
        {
            Add(
                errors,
                nameof(request.NewStatus),
                "INVALID_PROGRESS_STATUS");
        }

        ValidateVersion(
            errors,
            request.ExpectedVersion);

        ValidateKey(errors, request.IdempotencyKey);

        return new HelpValidationResult(errors);
    }

    public HelpValidationResult Validate(
        CompleteHelpRequestDto request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var errors = NewErrors();

        ValidateId(
            errors,
            nameof(request.RequestId),
            request.RequestId);

        ValidateVersion(
            errors,
            request.ExpectedVersion);

        ValidateKey(errors, request.IdempotencyKey);

        return new HelpValidationResult(errors);
    }

    public HelpValidationResult Validate(
        SubmitHelpFeedbackRequestDto request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var errors = NewErrors();

        ValidateId(
            errors,
            nameof(request.RequestId),
            request.RequestId);

        if (request.Stars < 1 ||
            request.Stars > 5)
        {
            Add(
                errors,
                nameof(request.Stars),
                "INVALID_RATING");
        }

        ValidateText(
            errors,
            nameof(request.Comment),
            request.Comment,
            _options.MaximumFeedbackCommentLength,
            required: false);

        ValidateKey(errors, request.IdempotencyKey);

        return new HelpValidationResult(errors);
    }

    public HelpValidationResult Validate(
        UpdateHelpingModeRequestDto request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var errors = NewErrors();

        ValidateVersion(
            errors,
            request.ExpectedVersion);

        ValidateKey(errors, request.IdempotencyKey);

        return new HelpValidationResult(errors);
    }

    public HelpValidationResult Validate(
        UpdateHelperAvailabilityRequestDto request,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(request);

        var errors = NewErrors();

        if (request.IsAvailable)
        {
            ValidateLocation(
                errors,
                request.Latitude,
                request.Longitude,
                request.LocationCapturedAt,
                request.LocationSharingConsent,
                now);
        }
        else if (
            request.Latitude.HasValue ||
            request.Longitude.HasValue ||
            request.LocationCapturedAt.HasValue)
        {
            Add(
                errors,
                "Location",
                "LOCATION_NOT_REQUIRED_WHEN_UNAVAILABLE");
        }

        ValidateVersion(
            errors,
            request.ExpectedVersion);

        ValidateKey(errors, request.IdempotencyKey);

        return new HelpValidationResult(errors);
    }

    private void ValidateLocation(
        List<HelpValidationError> errors,
        double? latitude,
        double? longitude,
        DateTimeOffset? capturedAt,
        bool consent,
        DateTimeOffset now)
    {
        var result = LocationValidationPolicy.Validate(
            latitude,
            longitude,
            capturedAt,
            consent,
            now,
            _options.MaximumLocationAge);

        foreach (var failure in result.Failures)
        {
            Add(
                errors,
                "Location",
                failure.ToString());
        }
    }

    private static void ValidateId(
        List<HelpValidationError> errors,
        string field,
        Guid value)
    {
        if (value == Guid.Empty)
        {
            Add(errors, field, "INVALID_ID");
        }
    }

    private static void ValidateText(
        List<HelpValidationError> errors,
        string field,
        string? value,
        int maximumLength,
        bool required)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            if (required)
            {
                Add(errors, field, "REQUIRED");
            }
        }

        if (field == "Details" &&
            !string.IsNullOrWhiteSpace(value) &&
            value.Length <
                HelpApprovedValidationLimits.MinimumDescriptionLength)
        {
            Add(errors, field, "MINIMUM_LENGTH_NOT_MET");
        }

        // Approved upper limits cannot be bypassed
        // through a larger configured maximum.

        if (field == "Details")
        {
            maximumLength = Math.Min(
                maximumLength,
                HelpApprovedValidationLimits.MaximumDescriptionLength);
        }

        if (field == "Comment")
        {
            maximumLength = Math.Min(
                maximumLength,
                HelpApprovedValidationLimits.MaximumFeedbackCommentLength);
        }

        if (field == "Reason")
        {
            maximumLength = Math.Min(
                maximumLength,
                HelpApprovedValidationLimits
                    .MaximumCancellationReasonLength);
        }

        if (value is not null &&
            value.Length > maximumLength)
        {
            Add(errors, field, "MAXIMUM_LENGTH_EXCEEDED");
        }

        if (value is not null &&
            value.Any(character =>
                char.IsControl(character) &&
                character is not ('\r' or '\n' or '\t')))
        {
            Add(
                errors,
                field,
                "INVALID_CONTROL_CHARACTER");
        }
    }

    private static void ValidateVersion(
        List<HelpValidationError> errors,
        string? value)
    {
        if (!ConcurrencyVersionValidator.IsValid(value))
        {
            Add(
                errors,
                "ExpectedVersion",
                "INVALID_CONCURRENCY_VERSION");
        }
    }

    private void ValidateKey(
        List<HelpValidationError> errors,
        string? value)
    {
        if (!IdempotencyKeyValidator.IsValid(
                value,
                _options.MaximumIdempotencyKeyLength))
        {
            Add(
                errors,
                "IdempotencyKey",
                "INVALID_IDEMPOTENCY_KEY");
        }
    }

    private static List<HelpValidationError> NewErrors()
    {
        return new List<HelpValidationError>();
    }

    private static void Add(
        List<HelpValidationError> errors,
        string field,
        string code)
    {
        errors.Add(
            new HelpValidationError(field, code));
    }
}
