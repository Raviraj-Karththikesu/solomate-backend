using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Configurations.Entities;

public class AttachmentConfiguration : IEntityTypeConfiguration<Attachment>
{
    public void Configure(EntityTypeBuilder<Attachment> entity)
    {
        entity.ToTable("Attachments", table =>
        {
            table.HasCheckConstraint(
                "CK_Attachments_StorageKey_Nonblank",
                ProfileTextChecks.Nonblank("StorageKey"));
            table.HasCheckConstraint(
                "CK_Attachments_OriginalName_Nonblank",
                ProfileTextChecks.Nonblank("OriginalName"));
            table.HasCheckConstraint(
                "CK_Attachments_MimeType_Nonblank",
                ProfileTextChecks.Nonblank("MimeType"));
            table.HasCheckConstraint(
                "CK_Attachments_SizeBytes",
                "[SizeBytes] > 0");
            table.HasCheckConstraint(
                "CK_Attachments_Status",
                ConnectMeSql.ExactCode("Status", "'Pending', 'Ready', 'Rejected'"));
            table.HasCheckConstraint(
                "CK_Attachments_RevocationTime",
                "[RevokedAt] >= [CreatedAt]");
            table.HasCheckConstraint(
                "CK_Attachments_CreatedAt_Utc",
                ConnectMeSql.Utc("CreatedAt"));
            table.HasCheckConstraint(
                "CK_Attachments_RevokedAt_Utc",
                ConnectMeSql.Utc("RevokedAt"));
        });

        entity.HasKey(x => x.AttachmentId);

        entity.Property(x => x.StorageKey)
            .HasMaxLength(500)
            .IsRequired();

        entity.Property(x => x.OriginalName)
            .HasMaxLength(255)
            .IsRequired();

        entity.Property(x => x.MimeType)
            .IsUnicode(false)
            .HasMaxLength(127)
            .IsRequired();

        entity.Property(x => x.Status)
            .IsUnicode(false)
            .HasMaxLength(16)
            .UseCollation(ConnectMeSql.BinaryCollation)
            .IsRequired()
            .HasDefaultValue("Pending");

        entity.Property(x => x.CreatedAt)
            .HasColumnType("datetimeoffset(7)");

        entity.Property(x => x.RevokedAt)
            .HasColumnType("datetimeoffset(7)");

        entity.HasOne<Connection>()
            .WithMany()
            .HasForeignKey(x => x.ConnectionId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.UploaderId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne<Message>()
            .WithMany()
            .HasForeignKey(x => new { x.ConnectionId, x.MessageId })
            .HasPrincipalKey(x => new { x.ConnectionId, x.MessageId })
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasIndex(x => new { x.ConnectionId, x.MessageId });

        entity.HasIndex(x => new { x.Status, x.CreatedAt });
    }
}
