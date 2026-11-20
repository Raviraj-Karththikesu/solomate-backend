using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Configurations.Entities;

public class ActivitySelectionConfiguration
    : IEntityTypeConfiguration<ActivitySelection>
{
    public void Configure(EntityTypeBuilder<ActivitySelection> entity)
    {
        entity.ToTable("ActivitySelections");

        entity.HasKey(selection => selection.SelectionId);

        entity.HasOne<Trip>()
            .WithMany()
            .HasForeignKey(selection => selection.TripId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne<Interest>()
            .WithMany()
            .HasForeignKey(selection => selection.InterestId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasIndex(selection => new
        {
            selection.TripId,
            selection.InterestId
        }).IsUnique();
    }
}
