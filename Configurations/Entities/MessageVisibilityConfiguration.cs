using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Configurations.Entities;

public class MessageVisibilityConfiguration : IEntityTypeConfiguration<MessageVisibility>
{
    public void Configure(EntityTypeBuilder<MessageVisibility> entity)
    {
        entity.ToTable("MessageVisibilities", table =>
        {
            table.HasCheckConstraint(
                "CK_MessageVisibilities_HiddenAt_Utc",
                ConnectMeSql.Utc("HiddenAt"));
        });

        entity.HasKey(x => new { x.MessageId, x.UserId });

        entity.Property(x => x.HiddenAt)
            .HasColumnType("datetimeoffset(7)");

        entity.HasOne<Message>()
            .WithMany()
            .HasForeignKey(x => x.MessageId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
