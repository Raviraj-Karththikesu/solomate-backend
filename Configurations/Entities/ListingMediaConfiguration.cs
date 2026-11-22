using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Configurations.Entities;

public class ListingMediaConfiguration
    : IEntityTypeConfiguration<ListingMedia>
{
    public void Configure(EntityTypeBuilder<ListingMedia> entity)
    {
        entity.ToTable("ListingMedia", table =>
        {
            table.HasCheckConstraint(
                "CK_ListingMedia_StorageKey_Nonblank",
                ProfileTextChecks.Nonblank("StorageKey"));

            table.HasCheckConstraint(
                "CK_ListingMedia_MediaType_Nonblank",
                ProfileTextChecks.Nonblank("MediaType"));

            table.HasCheckConstraint(
                "CK_ListingMedia_SortOrder",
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

        entity.HasOne<ProviderListing>()
            .WithMany()
            .HasForeignKey(x => x.ListingId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasIndex(x => new
        {
            x.ListingId,
            x.SortOrder
        }).IsUnique();
    }
}
