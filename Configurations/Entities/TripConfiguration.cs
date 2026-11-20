using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Configurations.Entities;

public class TripConfiguration : IEntityTypeConfiguration<Trip>
{
    public void Configure(EntityTypeBuilder<Trip> entity)
    {
        entity.ToTable("Trips", table =>
        {
            table.HasCheckConstraint(
                "CK_Trips_DateRange",
                "[EndDate] >= [StartDate]");
            table.HasCheckConstraint(
                "CK_Trips_Status_Allowed",
                "[Status] IN (N'Draft', N'Saved', N'InProgress', N'Completed', N'Cancelled')");
            table.HasCheckConstraint(
                "CK_Trips_StartCoordinates_Pair",
                "([StartLatitude] IS NULL AND [StartLongitude] IS NULL) OR " +
                "([StartLatitude] IS NOT NULL AND [StartLongitude] IS NOT NULL)");
            table.HasCheckConstraint(
                "CK_Trips_DestinationCoordinates_Pair",
                "([DestinationLatitude] IS NULL AND [DestinationLongitude] IS NULL) OR " +
                "([DestinationLatitude] IS NOT NULL AND [DestinationLongitude] IS NOT NULL)");
            table.HasCheckConstraint(
                "CK_Trips_StartLatitude_Range",
                "[StartLatitude] IS NULL OR " +
                "([StartLatitude] >= -90 AND [StartLatitude] <= 90)");
            table.HasCheckConstraint(
                "CK_Trips_StartLongitude_Range",
                "[StartLongitude] IS NULL OR " +
                "([StartLongitude] >= -180 AND [StartLongitude] <= 180)");
            table.HasCheckConstraint(
                "CK_Trips_DestinationLatitude_Range",
                "[DestinationLatitude] IS NULL OR " +
                "([DestinationLatitude] >= -90 AND [DestinationLatitude] <= 90)");
            table.HasCheckConstraint(
                "CK_Trips_DestinationLongitude_Range",
                "[DestinationLongitude] IS NULL OR " +
                "([DestinationLongitude] >= -180 AND [DestinationLongitude] <= 180)");
            table.HasCheckConstraint(
                "CK_Trips_SoftDelete_Consistency",
                "([IsDeleted] = 0 AND [DeletedAtUtc] IS NULL) OR " +
                "([IsDeleted] = 1 AND [DeletedAtUtc] IS NOT NULL)");
        });

        entity.HasKey(trip => trip.TripId);

        entity.Property(trip => trip.Title)
            .IsRequired()
            .HasMaxLength(140);

        entity.Property(trip => trip.StartLatitude)
            .HasPrecision(9, 6);

        entity.Property(trip => trip.StartLongitude)
            .HasPrecision(9, 6);

        entity.Property(trip => trip.DestinationLatitude)
            .HasPrecision(9, 6);

        entity.Property(trip => trip.DestinationLongitude)
            .HasPrecision(9, 6);

        entity.Property(trip => trip.StartLocationSource)
            .IsRequired()
            .HasMaxLength(30);

        entity.Property(trip => trip.DestinationLocationSource)
            .IsRequired()
            .HasMaxLength(30);

        entity.Property(trip => trip.Status)
            .IsRequired()
            .HasMaxLength(20);

        entity.Property(trip => trip.TravelMode)
            .IsRequired()
            .HasMaxLength(20);

        entity.Property(trip => trip.RowVersion)
            .IsRowVersion();

        entity.HasOne<User>()
            .WithMany()
            .HasForeignKey(trip => trip.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne<District>()
            .WithMany()
            .HasForeignKey(trip => trip.DistrictId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne<Location>()
            .WithMany()
            .HasForeignKey(trip => trip.StartLocationId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne<Location>()
            .WithMany()
            .HasForeignKey(trip => trip.DestinationLocationId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasIndex(trip => new
        {
            trip.UserId,
            trip.Status,
            trip.StartDate
        });
    }
}
