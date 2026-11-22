using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Configurations.Entities;

public class SavedPlaceConfiguration : IEntityTypeConfiguration<SavedPlace>
{
    public void Configure(EntityTypeBuilder<SavedPlace> entity)
    {
        entity.ToTable("SavedPlaces");

        entity.HasKey(x => new { x.UserId, x.AttractionId });

        entity.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne<Attraction>()
            .WithMany()
            .HasForeignKey(x => x.AttractionId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasIndex(x => x.AttractionId);
    }
}
