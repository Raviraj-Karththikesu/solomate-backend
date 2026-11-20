using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Configurations.Entities;

public class TripStopConfiguration : IEntityTypeConfiguration<TripStop>
{
    public void Configure(EntityTypeBuilder<TripStop> entity)
    {
        entity.ToTable("TripStops", table =>
        {
            table.HasCheckConstraint(
                "CK_TripStops_SortOrder_Positive",
                "[SortOrder] >= 1");
            table.HasCheckConstraint(
                "CK_TripStops_VisitMinutes_Positive",
                "[VisitMinutes] > 0");
            table.HasCheckConstraint(
                "CK_TripStops_PlannedTimeRange",
                "[PlannedArrivalUtc] IS NULL OR " +
                "[PlannedDepartureUtc] IS NULL OR " +
                "[PlannedDepartureUtc] >= [PlannedArrivalUtc]");
        });

        entity.HasKey(stop => stop.TripStopId);

        entity.Property(stop => stop.Notes)
            .HasMaxLength(500);

        entity.Property(stop => stop.StopStatus)
            .IsRequired()
            .HasMaxLength(20);

        entity.HasOne<Trip>()
            .WithMany()
            .HasForeignKey(stop => stop.TripId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne<ItineraryDay>()
            .WithMany()
            .HasForeignKey(stop => new
            {
                stop.TripId,
                stop.DayId
            })
            .HasPrincipalKey(day => new
            {
                day.TripId,
                day.DayId
            })
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne<Attraction>()
            .WithMany()
            .HasForeignKey(stop => stop.AttractionId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasIndex(stop => new
        {
            stop.DayId,
            stop.SortOrder
        }).IsUnique();

        entity.HasIndex(stop => new
        {
            stop.TripId,
            stop.AttractionId
        }).IsUnique();
    }
}
