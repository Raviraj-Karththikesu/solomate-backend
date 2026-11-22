using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Solo_Mate_backend.Configurations;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Configurations.Entities;

public sealed class HelpStatusHistoryConfiguration
    : IEntityTypeConfiguration<HelpStatusHistory>
{
    public void Configure(
        EntityTypeBuilder<HelpStatusHistory> entity)
    {
        entity.ToTable("HelpStatusHistories", table =>
        {
            table.HasCheckConstraint(
                "CK_HelpStatusHistories_PreviousRequestStatus",
                "[PreviousRequestStatus] IS NULL OR " +
                "[PreviousRequestStatus] BETWEEN 1 AND 9");

            table.HasCheckConstraint(
                "CK_HelpStatusHistories_NewRequestStatus",
                "[NewRequestStatus] BETWEEN 1 AND 9");

            table.HasCheckConstraint(
                "CK_HelpStatusHistories_PreviousAssignmentStatus",
                "[PreviousAssignmentStatus] IS NULL OR " +
                "[PreviousAssignmentStatus] BETWEEN 1 AND 5");

            table.HasCheckConstraint(
                "CK_HelpStatusHistories_NewAssignmentStatus",
                "[NewAssignmentStatus] IS NULL OR " +
                "[NewAssignmentStatus] BETWEEN 1 AND 5");

            table.HasCheckConstraint(
                "CK_HelpStatusHistories_AssignmentReference",
                "[HelpAssignmentId] IS NOT NULL OR " +
                "([PreviousAssignmentStatus] IS NULL AND " +
                "[NewAssignmentStatus] IS NULL)");

            table.HasCheckConstraint(
                "CK_HelpStatusHistories_ActionCode",
                ProfileTextChecks.Nonblank("ActionCode") +
                " AND DATALENGTH([ActionCode]) = " +
                "DATALENGTH(RTRIM([ActionCode]))");

            table.HasCheckConstraint(
                "CK_HelpStatusHistories_OccurredAt_Utc",
                "DATEPART(TZOFFSET, [OccurredAt]) = 0");
        });

        entity.HasKey(x => x.Id);

        entity.Property(x => x.Id)
            .ValueGeneratedNever();

        entity.Property(x => x.PreviousRequestStatus)
            .HasColumnType("int");

        entity.Property(x => x.NewRequestStatus)
            .HasConversion<int>()
            .IsRequired();

        entity.Property(x => x.PreviousAssignmentStatus)
            .HasColumnType("int");

        entity.Property(x => x.NewAssignmentStatus)
            .HasColumnType("int");

        entity.Property(x => x.ActionCode)
            .HasMaxLength(50)
            .UseCollation("Latin1_General_100_BIN2")
            .IsRequired();

        entity.Property(x => x.Reason)
            .HasMaxLength(200)
            .IsRequired(false);

        entity.Property(x => x.OccurredAt)
            .HasColumnType("datetimeoffset(7)");

        entity.HasOne<HelpRequest>()
            .WithMany()
            .HasForeignKey(x => x.HelpRequestId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne<HelpAssignment>()
            .WithMany()
            .HasForeignKey(x => new
            {
                x.HelpAssignmentId,
                x.HelpRequestId
            })
            .HasPrincipalKey(x => new
            {
                x.Id,
                x.HelpRequestId
            })
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne<HelpOffer>()
            .WithMany()
            .HasForeignKey(x => new
            {
                x.HelpOfferId,
                x.HelpRequestId
            })
            .HasPrincipalKey(x => new
            {
                x.Id,
                x.HelpRequestId
            })
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.ActorUserId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasIndex(x => new
        {
            x.HelpRequestId,
            x.OccurredAt
        });

        entity.HasIndex(x => new
        {
            x.HelpAssignmentId,
            x.OccurredAt
        });

        entity.HasIndex(x => new
        {
            x.HelpOfferId,
            x.OccurredAt
        });
    }
}
