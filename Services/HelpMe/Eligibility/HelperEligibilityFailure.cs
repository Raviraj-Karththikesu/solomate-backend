namespace Solo_Mate_backend.Services.HelpMe.Eligibility;

public enum HelperEligibilityFailure
{
    InvalidRequesterIdentity = 1,
    InvalidHelperIdentity = 2,
    SelfMatchingNotAllowed = 3,
    TravelerRoleRequired = 4,
    InactiveAccount = 5,
    HelpingModeDisabled = 6,
    HelperUnavailable = 7,
    AccountRestricted = 8,
    BlockRelationshipExists = 9,
    CategoryMismatch = 10,
    LocationConsentRequired = 11,
    LocationMissing = 12,
    LocationStale = 13,
    InvalidLocationTimestamp = 14,
    AvailabilityTimestampMissing = 15,
    AvailabilityStale = 16,
    InvalidAvailabilityTimestamp = 17,
    HelperCapacityUnavailable = 18,
    DistanceUnavailable = 19,
    InvalidDistance = 20,
    OutsideSearchRadius = 21
}
