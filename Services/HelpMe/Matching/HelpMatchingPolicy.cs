using Solo_Mate_backend.Services.HelpMe.Configuration;
using Solo_Mate_backend.Services.HelpMe.Lifecycle;

namespace Solo_Mate_backend.Services.HelpMe.Matching;

public static class HelpMatchingPolicy
{
    public static HelpMatchingDecision Evaluate(
        HelpMatchingContext context,
        DateTimeOffset now,
        HelpMeMatchingOptions options)
    {
        ArgumentNullException.ThrowIfNull(context);

        ArgumentNullException.ThrowIfNull(options);

        if (context.RequestId == Guid.Empty ||
            !Enum.IsDefined(context.RequestStatus))
        {
            return Decision(
                HelpMatchingAction.InvalidState);
        }

        // Never reopen a terminal request.

        if (context.RequestStatus is
            HelpRequestStatus.Completed or
            HelpRequestStatus.Cancelled or
            HelpRequestStatus.Unfulfilled or
            HelpRequestStatus.Expired)
        {
            return Decision(
                HelpMatchingAction.StopMatching);
        }

        // Never start a new matching round after acceptance.

        if (context.HasActiveAssignment ||
            context.RequestStatus is
                HelpRequestStatus.Accepted or
                HelpRequestStatus.OnTheWay or
                HelpRequestStatus.Arrived)
        {
            return Decision(
                HelpMatchingAction.StopMatching);
        }

        if (context.RequestStatus is not
            (HelpRequestStatus.Searching or
             HelpRequestStatus.WaitingAcceptance))
        {
            return Decision(
                HelpMatchingAction.InvalidState);
        }

        if (context.RequestCreatedAt == default ||
            context.RequestCreatedAt > now ||
            context.CurrentRound < 0 ||
            context.CurrentRound >
                options.MaximumMatchingRounds)
        {
            return Decision(
                HelpMatchingAction.InvalidState);
        }

        if (context.RequestExpiresAt.HasValue &&
            context.RequestExpiresAt.Value <=
                context.RequestCreatedAt)
        {
            return Decision(
                HelpMatchingAction.InvalidState);
        }

        // Round zero represents matching not yet started.

        if (context.CurrentRound == 0 &&
            (context.HasPendingValidOffers ||
             context.IsCurrentRoundCompleted ||
             context.RequestStatus ==
                 HelpRequestStatus.WaitingAcceptance))
        {
            return Decision(
                HelpMatchingAction.InvalidState);
        }

        DateTimeOffset deadline;

        try
        {
            deadline = context.RequestCreatedAt
                .Add(options.OverallMatchingDeadline);
        }
        catch (ArgumentOutOfRangeException)
        {
            return Decision(
                HelpMatchingAction.InvalidState);
        }

        if (context.RequestExpiresAt.HasValue &&
            context.RequestExpiresAt.Value < deadline)
        {
            deadline = context.RequestExpiresAt.Value;
        }

        deadline = deadline.ToUniversalTime();

        // Overall expiry takes precedence over
        // matching exhaustion and pending offers.

        if (now >= deadline)
        {
            return Decision(
                HelpMatchingAction.MarkExpired,
                deadline);
        }

        if (context.CurrentRound == 0)
        {
            return StartRound(
                1,
                now,
                deadline,
                options);
        }

        // Pending valid offers must be resolved before
        // expanding the search radius.

        if (context.HasPendingValidOffers)
        {
            return Decision(
                HelpMatchingAction.WaitForCurrentRound,
                deadline);
        }

        if (!context.IsCurrentRoundCompleted)
        {
            return Decision(
                HelpMatchingAction.WaitForCurrentRound,
                deadline);
        }

        // Matching exhausted before overall expiry.

        if (context.CurrentRound >=
            options.MaximumMatchingRounds)
        {
            return Decision(
                HelpMatchingAction.MarkUnfulfilled,
                deadline);
        }

        return StartRound(
            context.CurrentRound + 1,
            now,
            deadline,
            options);
    }

    private static HelpMatchingDecision StartRound(
        int round,
        DateTimeOffset now,
        DateTimeOffset deadline,
        HelpMeMatchingOptions options)
    {
        var offerExpiry =
            HelpOfferExpiryPolicy.CalculateExpiry(
                now,
                deadline,
                options);

        if (!offerExpiry.HasValue)
        {
            return Decision(
                HelpMatchingAction.MarkExpired,
                deadline);
        }

        return new HelpMatchingDecision
        {
            Action = HelpMatchingAction.StartRound,

            NextRound = round,

            SearchRadiusKm =
                options.GetRadiusForRound(round),

            MatchingDeadline = deadline,

            LatestOfferExpiry = offerExpiry.Value
        };
    }

    private static HelpMatchingDecision Decision(
        HelpMatchingAction action,
        DateTimeOffset? deadline = null)
    {
        return new HelpMatchingDecision
        {
            Action = action,

            MatchingDeadline = deadline
        };
    }
}
