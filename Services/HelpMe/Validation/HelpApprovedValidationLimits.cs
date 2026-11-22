namespace Solo_Mate_backend.Services.HelpMe.Validation;

/// <summary>
/// Approved HelpMe business validation limits.
/// Category and urgency values remain configurable.
/// </summary>
public static class HelpApprovedValidationLimits
{
    public const int MinimumDescriptionLength = 10;

    public const int MaximumDescriptionLength = 500;

    public const int MinimumFeedbackRating = 1;

    public const int MaximumFeedbackRating = 5;

    public const int MaximumFeedbackCommentLength = 200;

    public static bool IsDescriptionLengthValid(
        string? description)
    {
        if (string.IsNullOrWhiteSpace(description))
        {
            return false;
        }

        return description.Length >= MinimumDescriptionLength &&
               description.Length <= MaximumDescriptionLength;
    }

    public static bool IsFeedbackRatingValid(int rating)
    {
        return rating >= MinimumFeedbackRating &&
               rating <= MaximumFeedbackRating;
    }

    public static bool IsFeedbackCommentLengthValid(
        string? comment)
    {
        return comment is null ||
               comment.Length <= MaximumFeedbackCommentLength;
    }

    public const int MaximumCancellationReasonLength = 200;

    public static bool IsCancellationReasonValid(
        string? reason)
    {
        if (reason is null)
        {
            return true;
        }

        if (reason.Length > MaximumCancellationReasonLength)
        {
            return false;
        }

        foreach (var character in reason)
        {
            if (char.IsControl(character) &&
                character != '\r' &&
                character != '\n' &&
                character != '\t')
            {
                return false;
            }
        }

        return true;
    }

}
