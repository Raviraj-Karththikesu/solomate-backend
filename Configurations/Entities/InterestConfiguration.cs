using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Configurations.Entities;

public class InterestConfiguration : IEntityTypeConfiguration<Interest>
{
    public void Configure(EntityTypeBuilder<Interest> entity)
    {
        entity.ToTable("Interests");

        entity.HasKey(interest => interest.InterestId);

        entity.Property(interest => interest.Name)
            .IsRequired()
            .HasMaxLength(100);

        entity.HasIndex(interest => interest.Name)
            .IsUnique();

        entity.HasIndex(interest => new
        {
            interest.IsActive,
            interest.Name
        });
    }
}
