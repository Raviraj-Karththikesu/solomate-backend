using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Configurations.Entities;

public class MessageReceiptConfiguration : IEntityTypeConfiguration<MessageReceipt>
{
    public void Configure(EntityTypeBuilder<MessageReceipt> entity)
    {
        entity.ToTable("MessageReceipts", table =>
        {
            table.HasCheckConstraint(
                "CK_MessageReceipts_ReadTime",
                "[ReadAt] IS NULL OR ([DeliveredAt] IS NOT NULL AND [ReadAt] >= [DeliveredAt])");
            table.HasCheckConstraint(
                "CK_MessageReceipts_DeliveredAt_Utc",
                ConnectMeSql.Utc("DeliveredAt"));
            table.HasCheckConstraint(
                "CK_MessageReceipts_ReadAt_Utc",
                ConnectMeSql.Utc("ReadAt"));
        });

        entity.HasKey(x => new { x.MessageId, x.RecipientId });

        entity.Property(x => x.DeliveredAt)
            .HasColumnType("datetimeoffset(7)");

        entity.Property(x => x.ReadAt)
            .HasColumnType("datetimeoffset(7)");

        entity.HasOne<Message>()
            .WithMany()
            .HasForeignKey(x => x.MessageId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.RecipientId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
