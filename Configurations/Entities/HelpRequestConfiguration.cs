using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Solo_Mate_backend.Configurations;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Configurations.Entities;

public sealed class HelpRequestConfiguration
    : IEntityTypeConfiguration<HelpRequest>
{
    public void Configure(
        EntityTypeBuilder<HelpRequest> entity)
    {
        entity.ToTable("HelpRequests", table =>
        {
            table.HasCheckConstraint(
                "CK_HelpRequests_CategoryCode",
                ProfileTextChecks.Nonblank("CategoryCode") +
                " AND DATALENGTH([CategoryCode]) = " +
                "DATALENGTH(RTRIM([CategoryCode]))");

            table.HasCheckConstraint(
                "CK_HelpRequests_UrgencyCode",
                ProfileTextChecks.Nonblank("UrgencyCode") +
                " AND DATALENGTH([UrgencyCode]) = " +
                "DATALENGTH(RTRIM([UrgencyCode]))");

            table.HasCheckConstraint(
                "CK_HelpRequests_Details",
                "DATALENGTH([Details]) BETWEEN 20 AND 1000 AND " +
                ProfileTextChecks.Nonblank("Details"));

            table.HasCheckConstraint(
                "CK_HelpRequests_Status",
                "[Status] BETWEEN 1 AND 9");

            table.HasCheckConstraint(
                "CK_HelpRequests_MatchingRound",
                "[MatchingRound] >= 0");

            table.HasCheckConstraint(
                "CK_HelpRequests_Latitude",
                "[Latitude] BETWEEN -90 AND 90");

            table.HasCheckConstraint(
                "CK_HelpRequests_Longitude",
                "[Longitude] BETWEEN -180 AND 180");

            table.HasCheckConstraint(
                "CK_HelpRequests_LocationSnapshot",
                "([Latitude] IS NULL AND " +
                "[Longitude] IS NULL AND " +
                "[LocationCapturedAt] IS NULL) OR " +
                "([Latitude] IS NOT NULL AND " +
                "[Longitude] IS NOT NULL AND " +
                "[LocationCapturedAt] IS NOT NULL AND " +
                "[LocationSharingConsent] = 1)");

            table.HasCheckConstraint(
                "CK_HelpRequests_LocationSharing",
                "[IsLocationSharingActive] = 0 OR " +
                "([LocationSharingConsent] = 1 AND " +
                "[Latitude] IS NOT NULL AND " +
                "[Longitude] IS NOT NULL AND " +
                "[LocationCapturedAt] IS NOT NULL AND " +
                "[Status] BETWEEN 1 AND 5)");

            table.HasCheckConstraint(
                "CK_HelpRequests_Completion",
                "([Status] = 6 AND " +
                "[CompletedAt] IS NOT NULL) OR " +
                "([Status] <> 6 AND " +
                "[CompletedAt] IS NULL)");

            table.HasCheckConstraint(
                "CK_HelpRequests_Cancellation",
                "([Status] = 7 AND " +
                "[CancelledAt] IS NOT NULL) OR " +
                "([Status] <> 7 AND " +
                "[CancelledAt] IS NULL)");

            table.HasCheckConstraint(
                "CK_HelpRequests_Utc",
                "DATEPART(TZOFFSET, [CreatedAt]) = 0 AND " +
                "DATEPART(TZOFFSET, [UpdatedAt]) = 0 AND " +
                "([LocationCapturedAt] IS NULL OR " +
                "DATEPART(TZOFFSET, [LocationCapturedAt]) = 0) AND " +
                "([ExpiresAt] IS NULL OR " +
                "DATEPART(TZOFFSET, [ExpiresAt]) = 0) AND " +
                "([CompletedAt] IS NULL OR " +
                "DATEPART(TZOFFSET, [CompletedAt]) = 0) AND " +
                "([CancelledAt] IS NULL OR " +
                "DATEPART(TZOFFSET, [CancelledAt]) = 0)");

            table.HasCheckConstraint(
                "CK_HelpRequests_TimestampOrder",
                "[UpdatedAt] >= [CreatedAt] AND " +
                "([ExpiresAt] IS NULL OR " +
                "[ExpiresAt] > [CreatedAt]) AND " +
                "([LocationCapturedAt] IS NULL OR " +
                "[LocationCapturedAt] <= [UpdatedAt]) AND " +
                "([CompletedAt] IS NULL OR " +
                "([CompletedAt] >= [CreatedAt] AND " +
                "[CompletedAt] <= [UpdatedAt])) AND " +
                "([CancelledAt] IS NULL OR " +
                "([CancelledAt] >= [CreatedAt] AND " +
                "[CancelledAt] <= [UpdatedAt]))");
        });

        entity.HasKey(x => x.Id);

        entity.Property(x => x.Id)
            .ValueGeneratedNever();

        entity.Property(x => x.CategoryCode)
            .HasMaxLength(50)
            .UseCollation("Latin1_General_100_BIN2")
            .IsRequired();

        entity.Property(x => x.UrgencyCode)
            .HasMaxLength(30)
            .UseCollation("Latin1_General_100_BIN2")
            .IsRequired();

        entity.Property(x => x.Details)
            .HasMaxLength(500)
            .IsRequired();

        entity.Property(x => x.LocationLabel)
            .HasMaxLength(100)
            .IsRequired(false);

        entity.Property(x => x.Status)
            .HasConversion<int>()
            .IsRequired();

        entity.Property(x => x.Latitude)
            .HasPrecision(9, 6);

        entity.Property(x => x.Longitude)
            .HasPrecision(9, 6);

        entity.Property(x => x.LocationCapturedAt)
            .HasColumnType("datetimeoffset(7)");

        entity.Property(x => x.CreatedAt)
            .HasColumnType("datetimeoffset(7)");

        entity.Property(x => x.UpdatedAt)
            .HasColumnType("datetimeoffset(7)");

        entity.Property(x => x.ExpiresAt)
            .HasColumnType("datetimeoffset(7)");

        entity.Property(x => x.CompletedAt)
            .HasColumnType("datetimeoffset(7)");

        entity.Property(x => x.CancelledAt)
            .HasColumnType("datetimeoffset(7)");

        entity.Property(x => x.RowVersion)
            .IsRowVersion();

        entity.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.RequesterUserId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasIndex(x => new
        {
            x.RequesterUserId,
            x.Status
        });

        entity.HasIndex(x => new
        {
            x.Status,
            x.ExpiresAt
        });

        entity.HasIndex(x => new
        {
            x.RequesterUserId,
            x.CreatedAt
        });

        entity.HasIndex(x => x.RequesterUserId)
            .HasDatabaseName("UX_HelpRequests_ActiveRequester")
            .IsUnique()
            .HasFilter("[Status] IN (1, 2, 3, 4, 5)");
    }
}
