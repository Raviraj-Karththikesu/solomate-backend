using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Solo_Mate_backend.Configurations;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Configurations.Entities;

public sealed class NotificationPreferenceConfiguration
    : IEntityTypeConfiguration<NotificationPreference>
{
    public void Configure(
        EntityTypeBuilder<NotificationPreference> entity)
    {
        entity.ToTable("NotificationPreferences", table =>
        {
            table.HasCheckConstraint(
                "CK_NotificationPreferences_Version",
                "[Version] > 0");

            table.HasCheckConstraint(
                "CK_NotificationPreferences_Utc",
                ConnectMeSql.Utc("UpdatedAt"));
        });

        entity.HasKey(x => x.UserId);

        entity.Property(x => x.UserId)
            .ValueGeneratedNever();

        entity.Property(x => x.PushEnabled)
            .HasDefaultValue(false);

        entity.Property(x => x.ConnectMePush)
            .HasDefaultValue(false);

        entity.Property(x => x.ChatPush)
            .HasDefaultValue(false);

        entity.Property(x => x.HelpMePush)
            .HasDefaultValue(false);

        entity.Property(x => x.Version)
            .IsConcurrencyToken()
            .ValueGeneratedNever();

        entity.Property(x => x.UpdatedAt)
            .HasColumnType("datetimeoffset(7)");

        entity.HasOne<User>()
            .WithOne()
            .HasForeignKey<NotificationPreference>(
                x => x.UserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
