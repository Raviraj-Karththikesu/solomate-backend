using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Configurations.Entities;

public class ReportDecisionConfiguration
    : IEntityTypeConfiguration<ReportDecision>
{
    public void Configure(
        EntityTypeBuilder<ReportDecision> entity)
    {
        entity.ToTable("ReportDecisions", table =>
        {
            table.HasCheckConstraint(
                "CK_ReportDecisions_Decision",
                ConnectMeSql.ExactCode(
                    "Decision",
                    "'Resolved', 'Dismissed'"));

            table.HasCheckConstraint(
                "CK_ReportDecisions_Reason_Nonblank",
                ProfileTextChecks.Nonblank("Reason"));

            table.HasCheckConstraint(
                "CK_ReportDecisions_CreatedAt_Utc",
                ConnectMeSql.Utc("CreatedAt"));
        });

        entity.HasKey(x => x.DecisionId);

        entity.Property(x => x.Decision)
            .IsUnicode(false)
            .HasMaxLength(16)
            .UseCollation(ConnectMeSql.BinaryCollation)
            .IsRequired();

        entity.Property(x => x.Reason)
            .HasMaxLength(1000)
            .IsRequired();

        entity.Property(x => x.CreatedAt)
            .HasColumnType("datetimeoffset(7)");

        entity.HasOne<Report>()
            .WithOne()
            .HasForeignKey<ReportDecision>(x => x.ReportId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.AdminUserId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasIndex(x => x.ReportId)
            .IsUnique();

        entity.HasIndex(x => new
        {
            x.AdminUserId,
            x.CreatedAt
        });
    }
}
