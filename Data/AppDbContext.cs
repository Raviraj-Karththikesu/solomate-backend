using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Configurations.Entities;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(
        DbContextOptions<AppDbContext> options)
        : base(options)
    {
    }

    public DbSet<User> Users => Set<User>();

    public DbSet<VerificationChallenge> VerificationChallenges =>
        Set<VerificationChallenge>();

    public DbSet<RefreshSession> RefreshSessions => Set<RefreshSession>();

    public DbSet<PasswordResetToken> PasswordResetTokens =>
        Set<PasswordResetToken>();

    public DbSet<ExternalIdentity> ExternalIdentities => Set<ExternalIdentity>();

    public DbSet<AuthAuditEvent> AuthAuditEvents => Set<AuthAuditEvent>();

    public DbSet<District> Districts => Set<District>();

    public DbSet<Location> Locations => Set<Location>();

    public DbSet<Interest> Interests => Set<Interest>();

    public DbSet<Attraction> Attractions => Set<Attraction>();

    public DbSet<AttractionInterest> AttractionInterests =>
        Set<AttractionInterest>();

    public DbSet<Trip> Trips => Set<Trip>();

    public DbSet<ItineraryDay> ItineraryDays => Set<ItineraryDay>();

    public DbSet<TripStop> TripStops => Set<TripStop>();

    public DbSet<ActivitySelection> ActivitySelections =>
        Set<ActivitySelection>();

    public DbSet<Profile> Profiles => Set<Profile>();

    public DbSet<UserPreference> UserPreferences => Set<UserPreference>();

    public DbSet<UserInterest> UserInterests => Set<UserInterest>();

    public DbSet<PersonalEmergencyContact> PersonalEmergencyContacts => Set<PersonalEmergencyContact>();

    public DbSet<SavedPlace> SavedPlaces => Set<SavedPlace>();

    public DbSet<DiscoveryPreference> DiscoveryPreferences => Set<DiscoveryPreference>();

    public DbSet<ConnectionRequest> ConnectionRequests => Set<ConnectionRequest>();

    public DbSet<Connection> Connections => Set<Connection>();

    public DbSet<Message> Messages => Set<Message>();

    public DbSet<Attachment> Attachments => Set<Attachment>();

    public DbSet<MessageReceipt> MessageReceipts => Set<MessageReceipt>();

    public DbSet<Block> Blocks => Set<Block>();

    public DbSet<ConversationPreference> ConversationPreferences => Set<ConversationPreference>();

    public DbSet<MessageVisibility> MessageVisibilities => Set<MessageVisibility>();

    public DbSet<MutationOperation> MutationOperations => Set<MutationOperation>();

    public DbSet<ChangeFeed> ChangeFeeds => Set<ChangeFeed>();

    public DbSet<Report> Reports => Set<Report>();

    public DbSet<ReportDecision> ReportDecisions => Set<ReportDecision>();

    public DbSet<AdminAuditEvent> AdminAuditEvents => Set<AdminAuditEvent>();

    public DbSet<AccountRestriction> AccountRestrictions => Set<AccountRestriction>();

    public DbSet<ProviderProfile> ProviderProfiles => Set<ProviderProfile>();

    public DbSet<ServiceCategory> ServiceCategories => Set<ServiceCategory>();

    public DbSet<ProviderListing> ProviderListings => Set<ProviderListing>();

    public DbSet<ListingMedia> ListingMedia => Set<ListingMedia>();

    public DbSet<AttractionMedia> AttractionMedia => Set<AttractionMedia>();

    public DbSet<ProviderDocument> ProviderDocuments => Set<ProviderDocument>();

    public DbSet<ProviderReviewDecision> ProviderReviewDecisions => Set<ProviderReviewDecision>();

    public DbSet<ListingReviewDecision> ListingReviewDecisions => Set<ListingReviewDecision>();

    public DbSet<DeviceToken> DeviceTokens => Set<DeviceToken>();

    public DbSet<NotificationPreference> NotificationPreferences => Set<NotificationPreference>();

    public DbSet<OutboxEvent> OutboxEvents => Set<OutboxEvent>();

    public DbSet<Notification> Notifications => Set<Notification>();

    public DbSet<DeliveryLog> DeliveryLogs => Set<DeliveryLog>();

    public DbSet<HelpRequest> HelpRequests => Set<HelpRequest>();

    public DbSet<HelperAvailability> HelperAvailabilities => Set<HelperAvailability>();

    public DbSet<HelperSkill> HelperSkills => Set<HelperSkill>();

    public DbSet<HelpOffer> HelpOffers => Set<HelpOffer>();

    public DbSet<HelpAssignment> HelpAssignments => Set<HelpAssignment>();

    public DbSet<HelpStatusHistory> HelpStatusHistories => Set<HelpStatusHistory>();

    public DbSet<HelpFeedback> HelpFeedbacks => Set<HelpFeedback>();

    public DbSet<IdempotencyOperation> IdempotencyOperations => Set<IdempotencyOperation>();

    protected override void OnModelCreating(
        ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.ApplyConfiguration(new UserConfiguration());
        modelBuilder.ApplyConfiguration(new VerificationChallengeConfiguration());
        modelBuilder.ApplyConfiguration(new RefreshSessionConfiguration());
        modelBuilder.ApplyConfiguration(new PasswordResetTokenConfiguration());
        modelBuilder.ApplyConfiguration(new ExternalIdentityConfiguration());
        modelBuilder.ApplyConfiguration(new AuthAuditEventConfiguration());
        modelBuilder.ApplyConfiguration(new DistrictConfiguration());
        modelBuilder.ApplyConfiguration(new LocationConfiguration());
        modelBuilder.ApplyConfiguration(new InterestConfiguration());
        modelBuilder.ApplyConfiguration(new AttractionConfiguration());
        modelBuilder.ApplyConfiguration(new AttractionInterestConfiguration());
        modelBuilder.ApplyConfiguration(new TripConfiguration());
        modelBuilder.ApplyConfiguration(new ItineraryDayConfiguration());
        modelBuilder.ApplyConfiguration(new TripStopConfiguration());
        modelBuilder.ApplyConfiguration(new ActivitySelectionConfiguration());
        modelBuilder.ApplyConfiguration(new ProfileConfiguration());
        modelBuilder.ApplyConfiguration(new UserPreferenceConfiguration());
        modelBuilder.ApplyConfiguration(new UserInterestConfiguration());
        modelBuilder.ApplyConfiguration(new PersonalEmergencyContactConfiguration());
        modelBuilder.ApplyConfiguration(new SavedPlaceConfiguration());
        modelBuilder.ApplyConfiguration(new DiscoveryPreferenceConfiguration());
        modelBuilder.ApplyConfiguration(new ConnectionRequestConfiguration());
        modelBuilder.ApplyConfiguration(new ConnectionConfiguration());
        modelBuilder.ApplyConfiguration(new MessageConfiguration());
        modelBuilder.ApplyConfiguration(new AttachmentConfiguration());
        modelBuilder.ApplyConfiguration(new MessageReceiptConfiguration());
        modelBuilder.ApplyConfiguration(new BlockConfiguration());
        modelBuilder.ApplyConfiguration(new ConversationPreferenceConfiguration());
        modelBuilder.ApplyConfiguration(new MessageVisibilityConfiguration());
        modelBuilder.ApplyConfiguration(new MutationOperationConfiguration());
        modelBuilder.ApplyConfiguration(new ChangeFeedConfiguration());
        modelBuilder.ApplyConfiguration(new ReportConfiguration());
        modelBuilder.ApplyConfiguration(new ReportDecisionConfiguration());
        modelBuilder.ApplyConfiguration(new AdminAuditEventConfiguration());
        modelBuilder.ApplyConfiguration(new AccountRestrictionConfiguration());
        modelBuilder.ApplyConfiguration(new ProviderProfileConfiguration());
        modelBuilder.ApplyConfiguration(new ServiceCategoryConfiguration());
        modelBuilder.ApplyConfiguration(new ProviderListingConfiguration());
        modelBuilder.ApplyConfiguration(new ListingMediaConfiguration());
        modelBuilder.ApplyConfiguration(new AttractionMediaConfiguration());
        modelBuilder.ApplyConfiguration(new ProviderDocumentConfiguration());
        modelBuilder.ApplyConfiguration(new ProviderReviewDecisionConfiguration());
        modelBuilder.ApplyConfiguration(new ListingReviewDecisionConfiguration());
        modelBuilder.ApplyConfiguration(new DeviceTokenConfiguration());
        modelBuilder.ApplyConfiguration(new NotificationPreferenceConfiguration());
        modelBuilder.ApplyConfiguration(new OutboxEventConfiguration());
        modelBuilder.ApplyConfiguration(new NotificationConfiguration());
        modelBuilder.ApplyConfiguration(new DeliveryLogConfiguration());
        modelBuilder.ApplyConfiguration(new HelpRequestConfiguration());
        modelBuilder.ApplyConfiguration(new HelperAvailabilityConfiguration());
        modelBuilder.ApplyConfiguration(new HelperSkillConfiguration());
        modelBuilder.ApplyConfiguration(new HelpOfferConfiguration());
        modelBuilder.ApplyConfiguration(new HelpAssignmentConfiguration());
        modelBuilder.ApplyConfiguration(new HelpStatusHistoryConfiguration());
        modelBuilder.ApplyConfiguration(new HelpFeedbackConfiguration());
        modelBuilder.ApplyConfiguration(new IdempotencyOperationConfiguration());
    }
}
