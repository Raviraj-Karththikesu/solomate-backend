using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Configurations.Entities;

public class ConversationPreferenceConfiguration : IEntityTypeConfiguration<ConversationPreference>
{
    public void Configure(EntityTypeBuilder<ConversationPreference> entity)
    {
        entity.ToTable("ConversationPreferences", table =>
        {
            table.HasCheckConstraint(
                "CK_ConversationPreferences_Cutoff",
                "[LastClearedSequence] >= 0");
            table.HasCheckConstraint(
                "CK_ConversationPreferences_Pin",
                "([IsPinned] = 1 AND [PinnedAt] IS NOT NULL) OR " +
                "([IsPinned] = 0 AND [PinnedAt] IS NULL)");
            table.HasCheckConstraint(
                "CK_ConversationPreferences_PinnedAt_Utc",
                ConnectMeSql.Utc("PinnedAt"));
            table.HasCheckConstraint(
                "CK_ConversationPreferences_UpdatedAt_Utc",
                ConnectMeSql.Utc("UpdatedAt"));
        });

        entity.HasKey(x => new { x.ConnectionId, x.UserId });

        entity.Property(x => x.IsPinned)
            .HasDefaultValue(false);

        entity.Property(x => x.PinnedAt)
            .HasColumnType("datetimeoffset(7)");

        entity.Property(x => x.IsMuted)
            .HasDefaultValue(false);

        entity.Property(x => x.IsArchived)
            .HasDefaultValue(false);

        entity.Property(x => x.MarkedUnread)
            .HasDefaultValue(false);

        entity.Property(x => x.HiddenFromInbox)
            .HasDefaultValue(false);

        entity.Property(x => x.LastClearedSequence)
            .HasDefaultValue(0L);

        entity.Property(x => x.UpdatedAt)
            .HasColumnType("datetimeoffset(7)");

        entity.Property(x => x.RowVersion)
            .IsRowVersion();

        entity.HasOne<Connection>()
            .WithMany()
            .HasForeignKey(x => x.ConnectionId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasIndex(x => new { x.UserId, x.ConnectionId });
    }
}
