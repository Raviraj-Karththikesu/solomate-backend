using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Configurations.Entities;

public class AttractionInterestConfiguration
    : IEntityTypeConfiguration<AttractionInterest>
{
    public void Configure(EntityTypeBuilder<AttractionInterest> entity)
    {
        entity.ToTable("AttractionInterests");

        entity.HasKey(attractionInterest => new
        {
            attractionInterest.AttractionId,
            attractionInterest.InterestId
        });

        entity.HasOne<Attraction>()
            .WithMany()
            .HasForeignKey(attractionInterest => attractionInterest.AttractionId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne<Interest>()
            .WithMany()
            .HasForeignKey(attractionInterest => attractionInterest.InterestId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasIndex(attractionInterest => attractionInterest.InterestId);
    }
}
