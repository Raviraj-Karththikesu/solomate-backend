using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Configurations.Entities;

public class ItineraryDayConfiguration
    : IEntityTypeConfiguration<ItineraryDay>
{
    public void Configure(EntityTypeBuilder<ItineraryDay> entity)
    {
        entity.ToTable("ItineraryDays", table =>
        {
            table.HasCheckConstraint(
                "CK_ItineraryDays_DayNumber_Positive",
                "[DayNumber] >= 1");
        });

        entity.HasKey(day => day.DayId);

        entity.HasAlternateKey(day => new
        {
            day.TripId,
            day.DayId
        });

        entity.Property(day => day.Notes)
            .HasMaxLength(500);

        entity.HasOne<Trip>()
            .WithMany()
            .HasForeignKey(day => day.TripId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasIndex(day => new
        {
            day.TripId,
            day.DayNumber
        }).IsUnique();
    }
}
