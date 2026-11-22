using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Solo_Mate_backend.Configurations;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Configurations.Entities;

public sealed class NotificationConfiguration
    : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> entity)
    {
        entity.ToTable("Notifications", table =>
        {
            table.HasCheckConstraint(
                "CK_Notifications_InboxSequence",
                "[InboxSequence] > 0");

            table.HasCheckConstraint(
                "CK_Notifications_Category",
                ProfileTextChecks.Nonblank("Category"));

            table.HasCheckConstraint(
                "CK_Notifications_Summary",
                ProfileTextChecks.Nonblank("Summary"));

            table.HasCheckConstraint(
                "CK_Notifications_TargetType",
                ProfileTextChecks.Nonblank("TargetType"));

            table.HasCheckConstraint(
                "CK_Notifications_TargetId",
                "[TargetId] <> " +
                "'00000000-0000-0000-0000-000000000000'");

            table.HasCheckConstraint(
                "CK_Notifications_Utc",
                ConnectMeSql.Utc("CreatedAt") + " AND " +
                ConnectMeSql.Utc("ExpiresAt") + " AND " +
                "([ReadAt] IS NULL OR " +
                ConnectMeSql.Utc("ReadAt") + ")");

            table.HasCheckConstraint(
                "CK_Notifications_ReadAt",
                "[ReadAt] IS NULL OR " +
                "[ReadAt] >= [CreatedAt]");
        });

        entity.HasKey(x => x.NotificationId);

        entity.HasAlternateKey(x => new
        {
            x.NotificationId,
            x.RecipientUserId
        });

        entity.Property(x => x.Category)
            .IsRequired()
            .HasColumnType("varchar(30)")
            .UseCollation(ConnectMeSql.BinaryCollation);

        entity.Property(x => x.Summary)
            .IsRequired()
            .HasColumnType("nvarchar(250)");

        entity.Property(x => x.TargetType)
            .IsRequired()
            .HasColumnType("varchar(40)")
            .UseCollation(ConnectMeSql.BinaryCollation);

        entity.Property(x => x.InboxSequence)
            .HasColumnType("bigint")
            .UseIdentityColumn(1, 1);

        entity.Property(x => x.CreatedAt)
            .HasColumnType("datetimeoffset(7)");

        entity.Property(x => x.ExpiresAt)
            .HasColumnType("datetimeoffset(7)");

        entity.Property(x => x.ReadAt)
            .HasColumnType("datetimeoffset(7)");

        entity.HasOne<OutboxEvent>()
            .WithMany()
            .HasForeignKey(x => x.EventId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.RecipientUserId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasIndex(x => new
        {
            x.EventId,
            x.RecipientUserId
        })
        .IsUnique();

        entity.HasIndex(x => x.InboxSequence)
            .IsUnique();

        entity.HasIndex(x => new
        {
            x.RecipientUserId,
            x.InboxSequence
        });

        entity.HasIndex(x => new
        {
            x.RecipientUserId,
            x.ReadAt,
            x.InboxSequence
        });
    }
}
