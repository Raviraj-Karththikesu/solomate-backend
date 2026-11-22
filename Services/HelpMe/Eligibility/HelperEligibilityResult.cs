namespace Solo_Mate_backend.Services.HelpMe.Eligibility;

public sealed class HelperEligibilityResult
{
    internal HelperEligibilityResult(
        IEnumerable<HelperEligibilityFailure> failures,
        bool hasPushNotificationConsent)
    {
        ArgumentNullException.ThrowIfNull(failures);

        Failures = Array.AsReadOnly(
            failures.Distinct().ToArray());

        CanReceiveOffer = Failures.Count == 0;

        CanReceiveOfferPush =
            CanReceiveOffer &&
            hasPushNotificationConsent;
    }

    public IReadOnlyList<HelperEligibilityFailure> Failures
    {
        get;
    }

    public bool CanReceiveOffer { get; }

    public bool CanReceiveOfferPush { get; }
}
