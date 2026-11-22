using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Configurations.Entities;

public class ProviderDocumentConfiguration
    : IEntityTypeConfiguration<ProviderDocument>
{
    public void Configure(EntityTypeBuilder<ProviderDocument> entity)
    {
        entity.ToTable("ProviderDocuments", table =>
        {
            table.HasCheckConstraint(
                "CK_ProviderDocuments_DocumentType_Nonblank",
                ProfileTextChecks.Nonblank("DocumentType"));

            table.HasCheckConstraint(
                "CK_ProviderDocuments_StorageKey_Nonblank",
                ProfileTextChecks.Nonblank("StorageKey"));

            table.HasCheckConstraint(
                "CK_ProviderDocuments_ExpiresAt_Utc",
                ConnectMeSql.Utc("ExpiresAt"));
        });

        entity.HasKey(x => x.DocumentId);

        entity.Property(x => x.DocumentType)
            .IsUnicode(false)
            .HasMaxLength(50)
            .UseCollation(ConnectMeSql.BinaryCollation)
            .IsRequired();

        entity.Property(x => x.StorageKey)
            .HasMaxLength(500)
            .IsRequired();

        entity.Property(x => x.ExpiresAt)
            .HasColumnType("datetimeoffset(7)");

        entity.HasOne<ProviderProfile>()
            .WithMany()
            .HasForeignKey(x => x.ProviderId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasIndex(x => new
        {
            x.ProviderId,
            x.DocumentType
        });
    }
}
