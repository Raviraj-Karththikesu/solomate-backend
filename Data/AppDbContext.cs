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
    }
}
