using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Configurations.Entities;

public class AttractionMediaConfiguration
    : IEntityTypeConfiguration<AttractionMedia>
{
    public void Configure(EntityTypeBuilder<AttractionMedia> entity)
    {
        entity.ToTable("AttractionMedia", table =>
        {
            table.HasCheckConstraint(
                "CK_AttractionMedia_StorageKey_Nonblank",
                ProfileTextChecks.Nonblank("StorageKey"));

            table.HasCheckConstraint(
                "CK_AttractionMedia_MediaType_Nonblank",
                ProfileTextChecks.Nonblank("MediaType"));

            table.HasCheckConstraint(
                "CK_AttractionMedia_SortOrder",
                "[SortOrder] >= 0");
        });

        entity.HasKey(x => x.MediaId);

        entity.Property(x => x.StorageKey)
            .HasMaxLength(500)
            .IsRequired();

        entity.Property(x => x.MediaType)
            .IsUnicode(false)
            .HasMaxLength(50)
            .UseCollation(ConnectMeSql.BinaryCollation)
            .IsRequired();

        entity.HasOne<Attraction>()
            .WithMany()
            .HasForeignKey(x => x.AttractionId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasIndex(x => new
        {
            x.AttractionId,
            x.SortOrder
        }).IsUnique();
    }
}
