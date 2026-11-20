using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Configurations.Entities;

public class DistrictConfiguration : IEntityTypeConfiguration<District>
{
    public void Configure(EntityTypeBuilder<District> entity)
    {
        entity.ToTable("Districts");

        entity.HasKey(district => district.DistrictId);

        entity.Property(district => district.Name)
            .IsRequired()
            .HasMaxLength(100);

        entity.HasIndex(district => district.Name)
            .IsUnique();

        entity.HasIndex(district => new
        {
            district.IsActive,
            district.Name
        });
    }
}
