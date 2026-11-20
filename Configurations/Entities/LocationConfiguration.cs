using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Configurations.Entities;

public class LocationConfiguration : IEntityTypeConfiguration<Location>
{
    public void Configure(EntityTypeBuilder<Location> entity)
    {
        entity.ToTable("Locations", table =>
        {
            table.HasCheckConstraint(
                "CK_Locations_Latitude_Range",
                "[Latitude] >= -90 AND [Latitude] <= 90");
            table.HasCheckConstraint(
                "CK_Locations_Longitude_Range",
                "[Longitude] >= -180 AND [Longitude] <= 180");
        });

        entity.HasKey(location => location.LocationId);

        entity.Property(location => location.Name)
            .IsRequired()
            .HasMaxLength(200);

        entity.Property(location => location.Latitude)
            .HasPrecision(9, 6);

        entity.Property(location => location.Longitude)
            .HasPrecision(9, 6);

        entity.HasOne<District>()
            .WithMany()
            .HasForeignKey(location => location.DistrictId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasIndex(location => new
        {
            location.DistrictId,
            location.IsActive,
            location.Name
        });
    }
}
