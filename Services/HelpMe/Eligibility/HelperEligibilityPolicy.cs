namespace Solo_Mate_backend.Services.HelpMe.Eligibility;

public static class HelperEligibilityPolicy
{
    public static HelperEligibilityResult Evaluate(
        HelperEligibilityContext context,
        DateTimeOffset now,
        TimeSpan maximumLocationAge,
        TimeSpan maximumAvailabilityAge,
        double searchRadiusKm)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (maximumLocationAge <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(maximumLocationAge));
        }

        if (maximumAvailabilityAge <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(maximumAvailabilityAge));
        }

        if (!double.IsFinite(searchRadiusKm) ||
            searchRadiusKm <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(searchRadiusKm));
        }

        var failures =
            new List<HelperEligibilityFailure>();

        if (context.RequesterUserId == Guid.Empty)
        {
            failures.Add(
                HelperEligibilityFailure.InvalidRequesterIdentity);
        }

        if (context.HelperUserId == Guid.Empty)
        {
            failures.Add(
                HelperEligibilityFailure.InvalidHelperIdentity);
        }

        if (context.RequesterUserId == context.HelperUserId)
        {
            failures.Add(
                HelperEligibilityFailure.SelfMatchingNotAllowed);
        }

        if (!context.IsTraveler)
        {
            failures.Add(
                HelperEligibilityFailure.TravelerRoleRequired);
        }

        if (!context.IsAccountActive)
        {
            failures.Add(
                HelperEligibilityFailure.InactiveAccount);
        }

        if (!context.HelpingModeEnabled)
        {
            failures.Add(
                HelperEligibilityFailure.HelpingModeDisabled);
        }

        if (!context.IsAvailable)
        {
            failures.Add(
                HelperEligibilityFailure.HelperUnavailable);
        }

        if (context.IsRestricted)
        {
            failures.Add(
                HelperEligibilityFailure.AccountRestricted);
        }

        if (context.HasBlockRelationship)
        {
            failures.Add(
                HelperEligibilityFailure.BlockRelationshipExists);
        }

        if (!context.MatchesRequestedCategory)
        {
            failures.Add(
                HelperEligibilityFailure.CategoryMismatch);
        }

        if (!context.HasLocationConsent)
        {
            failures.Add(
                HelperEligibilityFailure.LocationConsentRequired);
        }

        if (!context.LastLocationAt.HasValue)
        {
            failures.Add(
                HelperEligibilityFailure.LocationMissing);
        }
        else if (context.LastLocationAt.Value > now)
        {
            failures.Add(
                HelperEligibilityFailure.InvalidLocationTimestamp);
        }
        else if (
            now - context.LastLocationAt.Value >
            maximumLocationAge)
        {
            failures.Add(
                HelperEligibilityFailure.LocationStale);
        }

        if (!context.LastAvailabilityAt.HasValue)
        {
            failures.Add(
                HelperEligibilityFailure.AvailabilityTimestampMissing);
        }
        else if (context.LastAvailabilityAt.Value > now)
        {
            failures.Add(
                HelperEligibilityFailure.InvalidAvailabilityTimestamp);
        }
        else if (
            now - context.LastAvailabilityAt.Value >
            maximumAvailabilityAge)
        {
            failures.Add(
                HelperEligibilityFailure.AvailabilityStale);
        }

        if (!context.HasAvailableCapacity)
        {
            failures.Add(
                HelperEligibilityFailure.HelperCapacityUnavailable);
        }

        if (!context.DistanceKm.HasValue)
        {
            failures.Add(
                HelperEligibilityFailure.DistanceUnavailable);
        }
        else if (
            !double.IsFinite(context.DistanceKm.Value) ||
            context.DistanceKm.Value < 0)
        {
            failures.Add(
                HelperEligibilityFailure.InvalidDistance);
        }
        else if (context.DistanceKm.Value > searchRadiusKm)
        {
            failures.Add(
                HelperEligibilityFailure.OutsideSearchRadius);
        }

        return new HelperEligibilityResult(
            failures,
            context.HasPushNotificationConsent);
    }
}
