using Solo_Mate_backend.Services.HelpMe.Configuration;

namespace Solo_Mate_backend.Services.HelpMe.Matching;

public static class HelpOfferExpiryPolicy
{
    public static DateTimeOffset? CalculateExpiry(
        DateTimeOffset issuedAt,
        DateTimeOffset matchingDeadline,
        HelpMeMatchingOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        if (issuedAt >= matchingDeadline)
        {
            return null;
        }

        var remainingTime = matchingDeadline - issuedAt;

        var validity =
            options.OfferValidity < remainingTime
                ? options.OfferValidity
                : remainingTime;

        return issuedAt
            .Add(validity)
            .ToUniversalTime();
    }

    public static bool IsExpired(
        DateTimeOffset expiresAt,
        DateTimeOffset now)
    {
        return now >= expiresAt;
    }
}
