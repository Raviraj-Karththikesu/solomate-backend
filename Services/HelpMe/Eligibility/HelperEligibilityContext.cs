namespace Solo_Mate_backend.Services.HelpMe.Eligibility;

public sealed record HelperEligibilityContext
{
    public required Guid RequesterUserId { get; init; }

    public required Guid HelperUserId { get; init; }

    public required bool IsTraveler { get; init; }

    public required bool IsAccountActive { get; init; }

    public required bool HelpingModeEnabled { get; init; }

    public required bool IsAvailable { get; init; }

    public required bool IsRestricted { get; init; }

    public required bool HasBlockRelationship { get; init; }

    public required bool MatchesRequestedCategory { get; init; }

    public required bool HasLocationConsent { get; init; }

    public required DateTimeOffset? LastLocationAt { get; init; }

    public required DateTimeOffset? LastAvailabilityAt { get; init; }

    public required bool HasAvailableCapacity { get; init; }

    public required double? DistanceKm { get; init; }

    public required bool HasPushNotificationConsent { get; init; }
}
