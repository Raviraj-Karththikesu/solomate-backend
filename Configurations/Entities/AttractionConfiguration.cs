using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Configurations.Entities;

public class AttractionConfiguration : IEntityTypeConfiguration<Attraction>
{
    public void Configure(EntityTypeBuilder<Attraction> entity)
    {
        entity.ToTable("Attractions", table =>
        {
            table.HasCheckConstraint(
                "CK_Attractions_Latitude_Range",
                "[Latitude] >= -90 AND [Latitude] <= 90");
            table.HasCheckConstraint(
                "CK_Attractions_Longitude_Range",
                "[Longitude] >= -180 AND [Longitude] <= 180");
            table.HasCheckConstraint(
                "CK_Attractions_DefaultVisitMinutes_Positive",
                "[DefaultVisitMinutes] IS NULL OR [DefaultVisitMinutes] > 0");
        });

        entity.HasKey(attraction => attraction.AttractionId);

        entity.Property(attraction => attraction.Name)
            .IsRequired()
            .HasMaxLength(200);

        entity.Property(attraction => attraction.Description)
            .HasMaxLength(2000);

        entity.Property(attraction => attraction.Latitude)
            .HasPrecision(9, 6);

        entity.Property(attraction => attraction.Longitude)
            .HasPrecision(9, 6);

        entity.Property(attraction => attraction.HoursSource)
            .HasMaxLength(500);

        entity.HasOne<District>()
            .WithMany()
            .HasForeignKey(attraction => attraction.DistrictId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasIndex(attraction => new
        {
            attraction.DistrictId,
            attraction.IsActive,
            attraction.Name
        });
    }
}
