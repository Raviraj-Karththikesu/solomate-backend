using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Configurations.Entities;

public class ListingReviewDecisionConfiguration
    : IEntityTypeConfiguration<ListingReviewDecision>
{
    public void Configure(
        EntityTypeBuilder<ListingReviewDecision> entity)
    {
        entity.ToTable("ListingReviewDecisions", table =>
        {
            table.HasCheckConstraint(
                "CK_ListingReviewDecisions_Decision",
                ConnectMeSql.ExactCode(
                    "Decision",
                    "'Approved', 'ChangesRequested', 'Rejected'"));

            table.HasCheckConstraint(
                "CK_ListingReviewDecisions_Reason_Nonblank",
                ProfileTextChecks.Nonblank("Reason"));

            table.HasCheckConstraint(
                "CK_ListingReviewDecisions_CreatedAt_Utc",
                ConnectMeSql.Utc("CreatedAt"));
        });

        entity.HasKey(x => x.DecisionId);

        entity.Property(x => x.Decision)
            .IsUnicode(false)
            .HasMaxLength(20)
            .UseCollation(ConnectMeSql.BinaryCollation)
            .IsRequired();

        entity.Property(x => x.Reason)
            .HasMaxLength(1000)
            .IsRequired();

        entity.Property(x => x.InternalNotes)
            .HasMaxLength(2000);

        entity.Property(x => x.ExpectedVersion)
            .HasColumnType("binary(8)")
            .ValueGeneratedNever()
            .IsRequired();

        entity.Property(x => x.CreatedAt)
            .HasColumnType("datetimeoffset(7)");

        entity.HasOne<ProviderListing>()
            .WithMany()
            .HasForeignKey(x => x.ListingId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.AdminUserId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasIndex(x => new
        {
            x.ListingId,
            x.ExpectedVersion
        }).IsUnique();

        entity.HasIndex(x => new
        {
            x.ListingId,
            x.CreatedAt,
            x.DecisionId
        });

        entity.HasIndex(x => new
        {
            x.AdminUserId,
            x.CreatedAt
        });
    }
}
