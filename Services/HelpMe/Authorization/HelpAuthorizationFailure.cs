namespace Solo_Mate_backend.Services.HelpMe.Authorization;

public enum HelpAuthorizationFailure
{
    None = 0,
    AuthenticationRequired = 1,
    InvalidIdentity = 2,
    TravelerRoleRequired = 3,
    InactiveAccount = 4,
    AccountRestricted = 5,
    OwnershipRequired = 6,
    AssignedHelperRequired = 7,
    OfferRecipientRequired = 8,
    BlockRelationshipExists = 9,
    InvalidResourceState = 10,
    ActiveCancellationApprovalRequired = 11,
    HelperNotEligible = 12,
    InvalidResourceRelationship = 13,
    OfferExpired = 14,
    ExistingAssignment = 15,
    FeedbackAlreadyExists = 16
}
