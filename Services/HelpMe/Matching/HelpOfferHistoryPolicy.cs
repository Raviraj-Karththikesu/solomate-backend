using Solo_Mate_backend.Services.HelpMe.Contracts;
using Solo_Mate_backend.Services.HelpMe.Lifecycle;

namespace Solo_Mate_backend.Services.HelpMe.Matching;

/// <summary>
/// Evaluates existing offer history before a new
/// assistance offer is issued.
///
/// The repository must supply complete, trusted offer
/// history for the relevant request and candidate helper.
///
/// Passing this policy does not independently authorize
/// offer creation. All other matching, eligibility,
/// workload and lifecycle policies remain applicable.
/// </summary>
public static class HelpOfferHistoryPolicy
{
    public static bool HasDeclinedSameRequest(
        Guid requestId,
        Guid helperUserId,
        IEnumerable<HelpOfferSnapshot> offerHistory)
    {
        ValidateArguments(
            requestId,
            helperUserId,
            offerHistory);

        return offerHistory.Any(offer =>
        {
            ValidateOffer(offer);

            return offer.RequestId == requestId &&
                   offer.HelperUserId == helperUserId &&
                   offer.Status == HelpOfferStatus.Declined;
        });
    }

    public static bool CanIssueNewOffer(
        Guid requestId,
        Guid helperUserId,
        IEnumerable<HelpOfferSnapshot> offerHistory)
    {
        ValidateArguments(
            requestId,
            helperUserId,
            offerHistory);

        var hasExistingRelevantOffer = false;

        foreach (var offer in offerHistory)
        {
            ValidateOffer(offer);

            if (offer.RequestId != requestId ||
                offer.HelperUserId != helperUserId)
            {
                continue;
            }

            hasExistingRelevantOffer = true;
        }

        // A currently pending offer must not be duplicated.
        // An accepted or declined offer must not be repeated.
        //
        // Re-offer rules for expired and withdrawn offers
        // remain unapproved. Do not issue another offer
        // until an explicit policy is authorized.

        return !hasExistingRelevantOffer;
    }

    private static void ValidateArguments(
        Guid requestId,
        Guid helperUserId,
        IEnumerable<HelpOfferSnapshot> offerHistory)
    {
        if (requestId == Guid.Empty)
        {
            throw new ArgumentException(
                "Request identity is required.",
                nameof(requestId));
        }

        if (helperUserId == Guid.Empty)
        {
            throw new ArgumentException(
                "Helper identity is required.",
                nameof(helperUserId));
        }

        ArgumentNullException.ThrowIfNull(offerHistory);
    }

    private static void ValidateOffer(
        HelpOfferSnapshot offer)
    {
        if (offer is null ||
            offer.OfferId == Guid.Empty ||
            offer.RequestId == Guid.Empty ||
            offer.HelperUserId == Guid.Empty ||
            !Enum.IsDefined(offer.Status))
        {
            throw new InvalidOperationException(
                "Invalid HelpMe offer history.");
        }
    }
}
