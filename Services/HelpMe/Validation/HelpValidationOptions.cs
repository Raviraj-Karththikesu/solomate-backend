namespace Solo_Mate_backend.Services.HelpMe.Validation;

public sealed class HelpValidationOptions
{
    private readonly HashSet<string> _categories;

    private readonly HashSet<string> _urgencies;

    public HelpValidationOptions(
        IEnumerable<string> categories,
        IEnumerable<string> urgencies,
        int maximumDetailsLength,
        int maximumLocationLabelLength,
        int maximumCancellationReasonLength,
        int maximumFeedbackCommentLength,
        int maximumIdempotencyKeyLength,
        TimeSpan maximumLocationAge)
    {
        ArgumentNullException.ThrowIfNull(categories);

        ArgumentNullException.ThrowIfNull(urgencies);

        _categories = new HashSet<string>(
            categories,
            StringComparer.Ordinal);

        _urgencies = new HashSet<string>(
            urgencies,
            StringComparer.Ordinal);

        if (_categories.Count == 0 ||
            _categories.Any(string.IsNullOrWhiteSpace))
        {
            throw new ArgumentException(
                "Valid categories are required.",
                nameof(categories));
        }

        if (_urgencies.Count == 0 ||
            _urgencies.Any(string.IsNullOrWhiteSpace))
        {
            throw new ArgumentException(
                "Valid urgency values are required.",
                nameof(urgencies));
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(
            maximumDetailsLength);

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(
            maximumLocationLabelLength);

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(
            maximumCancellationReasonLength);

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(
            maximumFeedbackCommentLength);

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(
            maximumIdempotencyKeyLength);

        if (maximumLocationAge <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(maximumLocationAge));
        }

        MaximumDetailsLength = maximumDetailsLength;

        MaximumLocationLabelLength =
            maximumLocationLabelLength;

        MaximumCancellationReasonLength =
            maximumCancellationReasonLength;

        MaximumFeedbackCommentLength =
            maximumFeedbackCommentLength;

        MaximumIdempotencyKeyLength =
            maximumIdempotencyKeyLength;

        MaximumLocationAge = maximumLocationAge;
    }

    public int MaximumDetailsLength { get; }

    public int MaximumLocationLabelLength { get; }

    public int MaximumCancellationReasonLength { get; }

    public int MaximumFeedbackCommentLength { get; }

    public int MaximumIdempotencyKeyLength { get; }

    public TimeSpan MaximumLocationAge { get; }

    public bool IsAllowedCategory(string? value)
    {
        return value is not null &&
               _categories.Contains(value);
    }

    public bool IsAllowedUrgency(string? value)
    {
        return value is not null &&
               _urgencies.Contains(value);
    }
}
