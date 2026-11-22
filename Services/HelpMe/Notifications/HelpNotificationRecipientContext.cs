namespace Solo_Mate_backend.Services.HelpMe.Notifications;

/// <summary>
/// Trusted backend recipient projection.
/// Must not be populated directly from Flutter input.
/// </summary>
public sealed record HelpNotificationRecipientContext
{
    public required Guid RecipientUserId { get; init; }

    public required bool IsTraveler { get; init; }

    public required bool IsAccountActive { get; init; }

    public required bool IsRestricted { get; init; }

    public required bool HasBlockRelationship { get; init; }

    public required bool IsAuthorizedEventRecipient { get; init; }

    public required bool HelpingModeEnabled { get; init; }

    public required bool IsEligibleForNewOffers { get; init; }

    public required bool IsOfferStillPendingAndValid { get; init; }

    public required bool HasPushNotificationConsent { get; init; }

    public required bool IsNotificationCategoryEnabled { get; init; }
}

public sealed record HelpNotificationRecipientDecision(
    bool CanCreateInboxNotification,
    bool CanAttemptPushDelivery);
