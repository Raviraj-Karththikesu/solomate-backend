using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Configurations.Entities;

public class ProviderReviewDecisionConfiguration
    : IEntityTypeConfiguration<ProviderReviewDecision>
{
    public void Configure(
        EntityTypeBuilder<ProviderReviewDecision> entity)
    {
        entity.ToTable("ProviderReviewDecisions", table =>
        {
            table.HasCheckConstraint(
                "CK_ProviderReviewDecisions_Decision",
                ConnectMeSql.ExactCode(
                    "Decision",
                    "'Approved', 'ChangesRequested', 'Rejected'"));

            table.HasCheckConstraint(
                "CK_ProviderReviewDecisions_Reason_Nonblank",
                ProfileTextChecks.Nonblank("Reason"));

            table.HasCheckConstraint(
                "CK_ProviderReviewDecisions_CreatedAt_Utc",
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

        entity.HasOne<ProviderProfile>()
            .WithMany()
            .HasForeignKey(x => x.ProviderId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.AdminUserId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasIndex(x => new
        {
            x.ProviderId,
            x.ExpectedVersion
        }).IsUnique();

        entity.HasIndex(x => new
        {
            x.ProviderId,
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
