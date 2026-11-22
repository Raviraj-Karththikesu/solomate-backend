using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Configurations.Entities;

public class DiscoveryPreferenceConfiguration : IEntityTypeConfiguration<DiscoveryPreference>
{
    public void Configure(EntityTypeBuilder<DiscoveryPreference> entity)
    {
        entity.ToTable("DiscoveryPreferences", table =>
        {
            table.HasCheckConstraint(
                "CK_DiscoveryPreferences_UpdatedAtUtc_Utc",
                "DATEPART(TZOFFSET, [UpdatedAtUtc]) = 0");
        });

        entity.HasKey(x => x.UserId);

        entity.Property(x => x.UserId)
            .ValueGeneratedNever();

        entity.Property(x => x.DiscoveryEnabled)
            .HasDefaultValue(false);

        entity.Property(x => x.ShowOnlineStatus)
            .HasDefaultValue(false);

        entity.Property(x => x.NearMeEnabled)
            .HasDefaultValue(false);

        entity.Property(x => x.RowVersion)
            .IsRowVersion();

        entity.Property(x => x.UpdatedAtUtc)
            .HasColumnType("datetimeoffset(7)");

        entity.HasOne<User>()
            .WithOne()
            .HasForeignKey<DiscoveryPreference>(x => x.UserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
