using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Configurations.Entities;

public class ReportConfiguration
    : IEntityTypeConfiguration<Report>
{
    public void Configure(EntityTypeBuilder<Report> entity)
    {
        entity.ToTable("Reports", table =>
        {
            table.HasCheckConstraint(
                "CK_Reports_DifferentUsers",
                "[ReporterId] <> [ReportedUserId]");

            table.HasCheckConstraint(
                "CK_Reports_Origin_Nonblank",
                ProfileTextChecks.Nonblank("Origin"));

            table.HasCheckConstraint(
                "CK_Reports_Category_Nonblank",
                ProfileTextChecks.Nonblank("Category"));

            table.HasCheckConstraint(
                "CK_Reports_Status",
                ConnectMeSql.ExactCode(
                    "Status",
                    "'Open', 'Reviewing', 'Resolved', 'Dismissed'"));

            table.HasCheckConstraint(
                "CK_Reports_CreatedAt_Utc",
                ConnectMeSql.Utc("CreatedAt"));

            table.HasCheckConstraint(
                "CK_Reports_UpdatedAtUtc_Utc",
                ConnectMeSql.Utc("UpdatedAtUtc"));

            table.HasCheckConstraint(
                "CK_Reports_UpdateTime",
                "[UpdatedAtUtc] >= [CreatedAt]");
        });

        entity.HasKey(x => x.ReportId);

        entity.Property(x => x.Origin)
            .IsUnicode(false)
            .HasMaxLength(32)
            .UseCollation(ConnectMeSql.BinaryCollation)
            .IsRequired();

        entity.Property(x => x.Category)
            .HasMaxLength(80)
            .UseCollation(ConnectMeSql.BinaryCollation)
            .IsRequired();

        entity.Property(x => x.Details)
            .HasMaxLength(1000);

        entity.Property(x => x.Status)
            .IsUnicode(false)
            .HasMaxLength(16)
            .UseCollation(ConnectMeSql.BinaryCollation)
            .HasDefaultValue("Open")
            .IsRequired();

        entity.Property(x => x.CreatedAt)
            .HasColumnType("datetimeoffset(7)");

        entity.Property(x => x.UpdatedAtUtc)
            .HasColumnType("datetimeoffset(7)");

        entity.Property(x => x.RowVersion)
            .IsRowVersion();

        entity.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.ReporterId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.ReportedUserId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne<Message>()
            .WithMany()
            .HasForeignKey(x => x.MessageId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasIndex(x => new
        {
            x.CreatedAt,
            x.ReportId
        });

        entity.HasIndex(x => new
        {
            x.Status,
            x.CreatedAt,
            x.ReportId
        });

        entity.HasIndex(x => new
        {
            x.Origin,
            x.Category,
            x.CreatedAt,
            x.ReportId
        });

        entity.HasIndex(x => new
        {
            x.ReporterId,
            x.CreatedAt,
            x.ReportId
        });

        entity.HasIndex(x => new
        {
            x.ReportedUserId,
            x.CreatedAt,
            x.ReportId
        });

        entity.HasIndex(x => x.MessageId);
    }
}
