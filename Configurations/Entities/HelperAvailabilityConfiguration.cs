using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Configurations.Entities;

public sealed class HelperAvailabilityConfiguration
    : IEntityTypeConfiguration<HelperAvailability>
{
    public void Configure(
        EntityTypeBuilder<HelperAvailability> entity)
    {
        entity.ToTable("HelperAvailabilities", table =>
        {
            table.HasCheckConstraint(
                "CK_HelperAvailabilities_Latitude",
                "[Latitude] BETWEEN -90 AND 90");

            table.HasCheckConstraint(
                "CK_HelperAvailabilities_Longitude",
                "[Longitude] BETWEEN -180 AND 180");

            table.HasCheckConstraint(
                "CK_HelperAvailabilities_LocationSnapshot",
                "([Latitude] IS NULL AND " +
                "[Longitude] IS NULL AND " +
                "[LocationCapturedAt] IS NULL) OR " +
                "([Latitude] IS NOT NULL AND " +
                "[Longitude] IS NOT NULL AND " +
                "[LocationCapturedAt] IS NOT NULL AND " +
                "[LocationSharingConsent] = 1)");

            table.HasCheckConstraint(
                "CK_HelperAvailabilities_Utc",
                "DATEPART(TZOFFSET, [UpdatedAt]) = 0 AND " +
                "([LocationCapturedAt] IS NULL OR " +
                "DATEPART(TZOFFSET, [LocationCapturedAt]) = 0) AND " +
                "([LastAvailabilityAt] IS NULL OR " +
                "DATEPART(TZOFFSET, [LastAvailabilityAt]) = 0) AND " +
                "([LastHeartbeatAt] IS NULL OR " +
                "DATEPART(TZOFFSET, [LastHeartbeatAt]) = 0)");

            table.HasCheckConstraint(
                "CK_HelperAvailabilities_TimestampOrder",
                "([LocationCapturedAt] IS NULL OR " +
                "[LocationCapturedAt] <= [UpdatedAt]) AND " +
                "([LastAvailabilityAt] IS NULL OR " +
                "[LastAvailabilityAt] <= [UpdatedAt]) AND " +
                "([LastHeartbeatAt] IS NULL OR " +
                "[LastHeartbeatAt] <= [UpdatedAt])");
        });

        entity.HasKey(x => x.HelperUserId);

        entity.Property(x => x.HelperUserId)
            .ValueGeneratedNever();

        entity.Property(x => x.IsAvailable)
            .HasDefaultValue(false);

        entity.Property(x => x.LocationSharingConsent)
            .HasDefaultValue(false);

        entity.Property(x => x.Latitude)
            .HasPrecision(9, 6);

        entity.Property(x => x.Longitude)
            .HasPrecision(9, 6);

        entity.Property(x => x.LocationCapturedAt)
            .HasColumnType("datetimeoffset(7)");

        entity.Property(x => x.LastAvailabilityAt)
            .HasColumnType("datetimeoffset(7)");

        entity.Property(x => x.LastHeartbeatAt)
            .HasColumnType("datetimeoffset(7)");

        entity.Property(x => x.UpdatedAt)
            .HasColumnType("datetimeoffset(7)");

        entity.Property(x => x.RowVersion)
            .IsRowVersion();

        entity.HasOne<User>()
            .WithOne()
            .HasForeignKey<HelperAvailability>(
                x => x.HelperUserId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasIndex(x => new
        {
            x.IsAvailable,
            x.LastAvailabilityAt
        });

        entity.HasIndex(x => x.LocationCapturedAt);
    }
}
