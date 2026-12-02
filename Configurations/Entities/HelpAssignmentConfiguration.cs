using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Configurations.Entities;

public sealed class HelpAssignmentConfiguration
    : IEntityTypeConfiguration<HelpAssignment>
{
    public void Configure(
        EntityTypeBuilder<HelpAssignment> entity)
    {
        entity.ToTable("HelpAssignments", table =>
        {
            table.HasCheckConstraint(
                "CK_HelpAssignments_Status",
                "[Status] BETWEEN 1 AND 5");

            table.HasCheckConstraint(
                "CK_HelpAssignments_Completion",
                "([Status] = 4 AND [CompletedAt] IS NOT NULL) OR " +
                "([Status] <> 4 AND [CompletedAt] IS NULL)");

            table.HasCheckConstraint(
                "CK_HelpAssignments_Cancellation",
                "([Status] = 5 AND [CancelledAt] IS NOT NULL) OR " +
                "([Status] <> 5 AND [CancelledAt] IS NULL)");

            table.HasCheckConstraint(
                "CK_HelpAssignments_Progress",
                "([Status] = 1 AND " +
                "[OnTheWayAt] IS NULL AND [ArrivedAt] IS NULL) OR " +
                "([Status] = 2 AND " +
                "[OnTheWayAt] IS NOT NULL AND [ArrivedAt] IS NULL) OR " +
                "([Status] IN (3, 4) AND " +
                "[OnTheWayAt] IS NOT NULL AND [ArrivedAt] IS NOT NULL) OR " +
                "[Status] = 5");

            table.HasCheckConstraint(
                "CK_HelpAssignments_Utc",
                "DATEPART(TZOFFSET, [AssignedAt]) = 0 AND " +
                "DATEPART(TZOFFSET, [UpdatedAt]) = 0 AND " +
                "([OnTheWayAt] IS NULL OR " +
                "DATEPART(TZOFFSET, [OnTheWayAt]) = 0) AND " +
                "([ArrivedAt] IS NULL OR " +
                "DATEPART(TZOFFSET, [ArrivedAt]) = 0) AND " +
                "([CompletedAt] IS NULL OR " +
                "DATEPART(TZOFFSET, [CompletedAt]) = 0) AND " +
                "([CancelledAt] IS NULL OR " +
                "DATEPART(TZOFFSET, [CancelledAt]) = 0)");

            table.HasCheckConstraint(
                "CK_HelpAssignments_TimestampOrder",
                "[UpdatedAt] >= [AssignedAt] AND " +
                "([OnTheWayAt] IS NULL OR " +
                "([OnTheWayAt] >= [AssignedAt] AND " +
                "[OnTheWayAt] <= [UpdatedAt])) AND " +
                "([ArrivedAt] IS NULL OR " +
                "([OnTheWayAt] IS NOT NULL AND " +
                "[ArrivedAt] >= [OnTheWayAt] AND " +
                "[ArrivedAt] <= [UpdatedAt])) AND " +
                "([CompletedAt] IS NULL OR " +
                "([ArrivedAt] IS NOT NULL AND " +
                "[CompletedAt] >= [ArrivedAt] AND " +
                "[CompletedAt] <= [UpdatedAt])) AND " +
                "([CancelledAt] IS NULL OR " +
                "([CancelledAt] >= [AssignedAt] AND " +
                "[CancelledAt] <= [UpdatedAt] AND " +
                "([OnTheWayAt] IS NULL OR " +
                "[CancelledAt] >= [OnTheWayAt]) AND " +
                "([ArrivedAt] IS NULL OR " +
                "[CancelledAt] >= [ArrivedAt])))");
        });

        entity.HasKey(x => x.Id);

        entity.Property(x => x.Id)
            .ValueGeneratedNever();

        entity.HasAlternateKey(x => new
        {
            x.Id,
            x.HelpRequestId
        });

        entity.HasAlternateKey(x => new
        {
            x.HelpRequestId,
            x.HelperUserId
        });

        entity.Property(x => x.Status)
            .HasConversion<int>()
            .IsRequired();

        entity.Property(x => x.AssignedAt)
            .HasColumnType("datetimeoffset(7)");

        entity.Property(x => x.OnTheWayAt)
            .HasColumnType("datetimeoffset(7)");

        entity.Property(x => x.ArrivedAt)
            .HasColumnType("datetimeoffset(7)");

        entity.Property(x => x.CompletedAt)
            .HasColumnType("datetimeoffset(7)");

        entity.Property(x => x.CancelledAt)
            .HasColumnType("datetimeoffset(7)");

        entity.Property(x => x.UpdatedAt)
            .HasColumnType("datetimeoffset(7)");

        entity.Property(x => x.RowVersion)
            .IsRowVersion();

        // A request can have several assignments over its life (a helper may withdraw and
        // another helper take over), but only one that is not cancelled (see the index below).
        entity.HasOne<HelpRequest>()
            .WithMany()
            .HasForeignKey(x => x.HelpRequestId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne<HelpOffer>()
            .WithMany()
            .HasForeignKey(x => new
            {
                x.HelpOfferId,
                x.HelpRequestId,
                x.HelperUserId
            })
            .HasPrincipalKey(x => new
            {
                x.Id,
                x.HelpRequestId,
                x.HelperUserId
            })
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.HelperUserId)
            .OnDelete(DeleteBehavior.Restrict);

        // One live-or-completed assignment per request. Cancelled assignments are history and
        // do not block a new one (Assigned = 1, OnTheWay = 2, Arrived = 3, Completed = 4).
        entity.HasIndex(x => x.HelpRequestId)
            .HasDatabaseName("UX_HelpAssignments_HelpRequestId")
            .IsUnique()
            .HasFilter("[Status] IN (1, 2, 3, 4)");

        entity.HasIndex(x => x.HelpOfferId)
            .HasDatabaseName("UX_HelpAssignments_HelpOfferId")
            .IsUnique();

        entity.HasIndex(x => new
        {
            x.HelperUserId,
            x.Status
        });

        entity.HasIndex(x => x.HelperUserId)
            .HasDatabaseName("UX_HelpAssignments_ActiveHelper")
            .IsUnique()
            .HasFilter("[Status] IN (1, 2, 3)");
    }
}
