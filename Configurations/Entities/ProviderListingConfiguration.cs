using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Configurations.Entities;

public class ProviderListingConfiguration
    : IEntityTypeConfiguration<ProviderListing>
{
    public void Configure(EntityTypeBuilder<ProviderListing> entity)
    {
        entity.ToTable("ProviderListings", table =>
        {
            table.HasCheckConstraint(
                "CK_ProviderListings_MapPoint",
                "([Latitude] IS NULL AND [Longitude] IS NULL) OR " +
                "([Latitude] >= -90 AND [Latitude] <= 90 AND [Longitude] >= -180 AND [Longitude] <= 180)");

            table.HasCheckConstraint(
                "CK_ProviderListings_Title_Nonblank",
                ProfileTextChecks.Nonblank("Title"));

            table.HasCheckConstraint(
                "CK_ProviderListings_ListingType_Nonblank",
                ProfileTextChecks.Nonblank("ListingType"));

            table.HasCheckConstraint(
                "CK_ProviderListings_Status",
                ConnectMeSql.ExactCode(
                    "Status",
                    "'Draft', 'PendingReview', 'Published', 'ChangesRequested', 'Rejected', 'Unpublished', 'Archived'"));

            table.HasCheckConstraint(
                "CK_ProviderListings_PriceMin",
                "[PriceMin] IS NULL OR [PriceMin] >= 0");

            table.HasCheckConstraint(
                "CK_ProviderListings_PriceMax",
                "[PriceMax] IS NULL OR [PriceMax] >= 0");

            table.HasCheckConstraint(
                "CK_ProviderListings_PriceRange",
                "[PriceMin] IS NULL OR [PriceMax] IS NULL " +
                "OR [PriceMin] <= [PriceMax]");

            table.HasCheckConstraint(
                "CK_ProviderListings_CurrencyCode_Format",
                "[CurrencyCode] IS NULL OR " +
                "(DATALENGTH([CurrencyCode]) = 3 AND " +
                "[CurrencyCode] LIKE '[A-Z][A-Z][A-Z]')");

            table.HasCheckConstraint(
                "CK_ProviderListings_UpdatedAt_Utc",
                ConnectMeSql.Utc("UpdatedAt"));
        });

        entity.HasKey(x => x.ListingId);

        entity.Property(x => x.ListingType)
            .IsUnicode(false)
            .HasMaxLength(50)
            .UseCollation(ConnectMeSql.BinaryCollation)
            .IsRequired();

        entity.Property(x => x.Title)
            .HasMaxLength(150)
            .IsRequired();

        entity.Property(x => x.Description)
            .HasMaxLength(2000);

        entity.Property(x => x.LocationLabel)
            .HasMaxLength(200);

        entity.Property(x => x.Latitude)
            .HasPrecision(9, 6);

        entity.Property(x => x.Longitude)
            .HasPrecision(9, 6);

        entity.Property(x => x.PriceMin)
            .HasPrecision(18, 2);

        entity.Property(x => x.PriceMax)
            .HasPrecision(18, 2);

        entity.Property(x => x.CurrencyCode)
            .IsUnicode(false)
            .HasMaxLength(3)
            .UseCollation(ConnectMeSql.BinaryCollation);

        entity.Property(x => x.Status)
            .IsUnicode(false)
            .HasMaxLength(20)
            .UseCollation(ConnectMeSql.BinaryCollation)
            .HasDefaultValue("Draft")
            .IsRequired();

        entity.Property(x => x.UpdatedAt)
            .HasColumnType("datetimeoffset(7)");

        entity.Property(x => x.RowVersion)
            .IsRowVersion();

        entity.HasOne<ProviderProfile>()
            .WithMany()
            .HasForeignKey(x => x.ProviderId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne<ServiceCategory>()
            .WithMany()
            .HasForeignKey(x => x.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne<Attraction>()
            .WithMany()
            .HasForeignKey(x => x.AttractionId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasIndex(x => new
        {
            x.AttractionId,
            x.Status
        });

        entity.HasIndex(x => new
        {
            x.ProviderId,
            x.UpdatedAt,
            x.ListingId
        });

        entity.HasIndex(x => new
        {
            x.ProviderId,
            x.Status
        });

        entity.HasIndex(x => new
        {
            x.CategoryId,
            x.Status
        });

        entity.HasIndex(x => new
        {
            x.Status,
            x.UpdatedAt,
            x.ListingId
        });
    }
}
