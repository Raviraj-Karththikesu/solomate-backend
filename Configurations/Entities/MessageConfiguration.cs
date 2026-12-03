using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Configurations.Entities;

public class MessageConfiguration : IEntityTypeConfiguration<Message>
{
    public void Configure(EntityTypeBuilder<Message> entity)
    {
        entity.ToTable("Messages", table =>
        {
            table.HasCheckConstraint(
                "CK_Messages_Sequence",
                "[Sequence] > 0");
            table.HasCheckConstraint(
                "CK_Messages_RequestHash_Length",
                "DATALENGTH([RequestHash]) = 32");
            table.HasCheckConstraint(
                "CK_Messages_Kind",
                ConnectMeSql.ExactCode("Kind", "'Text', 'Image', 'Pdf', 'Location', 'Contact', 'TripShare'"));
            table.HasCheckConstraint(
                "CK_Messages_Reply",
                "[ReplyToMessageId] <> [MessageId]");
            table.HasCheckConstraint(
                "CK_Messages_PayloadJson",
                "ISJSON([PayloadJson]) = 1");
            table.HasCheckConstraint(
                "CK_Messages_Content",
                "([DeletedForEveryoneAt] IS NOT NULL AND [Text] IS NULL AND [PayloadJson] IS NULL) OR " +
                "([DeletedForEveryoneAt] IS NULL AND (" +
                "([Kind] = 'Text' AND [Text] IS NOT NULL AND " +
                ProfileTextChecks.Nonblank("Text") + " AND [PayloadJson] IS NULL) OR " +
                "([Kind] IN ('Image', 'Pdf') AND [PayloadJson] IS NULL) OR " +
                "([Kind] IN ('Location', 'Contact', 'TripShare') AND [PayloadJson] IS NOT NULL)))");
            table.HasCheckConstraint(
                "CK_Messages_EditTime",
                "[EditedAt] >= [SentAt]");
            table.HasCheckConstraint(
                "CK_Messages_DeletionTime",
                "[DeletedForEveryoneAt] >= [SentAt] AND ([EditedAt] IS NULL OR [DeletedForEveryoneAt] >= [EditedAt])");
            table.HasCheckConstraint(
                "CK_Messages_SentAt_Utc",
                ConnectMeSql.Utc("SentAt"));
            table.HasCheckConstraint(
                "CK_Messages_EditedAt_Utc",
                ConnectMeSql.Utc("EditedAt"));
            table.HasCheckConstraint(
                "CK_Messages_DeletedForEveryoneAt_Utc",
                ConnectMeSql.Utc("DeletedForEveryoneAt"));
        });

        entity.HasKey(x => x.MessageId);

        entity.HasAlternateKey(x => new { x.ConnectionId, x.MessageId });

        entity.Property(x => x.RequestHash)
            .HasColumnType("varbinary(32)")
            .HasMaxLength(32)
            .IsRequired();

        entity.Property(x => x.Kind)
            .IsUnicode(false)
            .HasMaxLength(16)
            .UseCollation(ConnectMeSql.BinaryCollation)
            .IsRequired();

        entity.Property(x => x.Text)
            .HasMaxLength(2000);

        entity.Property(x => x.PayloadJson)
            .HasColumnType("nvarchar(max)");

        entity.Property(x => x.SentAt)
            .HasColumnType("datetimeoffset(7)");

        entity.Property(x => x.EditedAt)
            .HasColumnType("datetimeoffset(7)");

        entity.Property(x => x.DeletedForEveryoneAt)
            .HasColumnType("datetimeoffset(7)");

        entity.Property(x => x.IsForwarded)
            .HasDefaultValue(false);

        entity.Property(x => x.RowVersion)
            .IsRowVersion();

        entity.HasOne<Connection>()
            .WithMany()
            .HasForeignKey(x => x.ConnectionId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.SenderId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne<Message>()
            .WithMany()
            .HasForeignKey(x => new { x.ConnectionId, x.ReplyToMessageId })
            .HasPrincipalKey(x => new { x.ConnectionId, x.MessageId })
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasIndex(x => new { x.SenderId, x.ClientMessageId })
            .IsUnique();

        entity.HasIndex(x => new { x.ConnectionId, x.Sequence })
            .IsUnique();
    }
}
