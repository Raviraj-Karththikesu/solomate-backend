using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Configurations.Entities;

public class ProfileConfiguration : IEntityTypeConfiguration<Profile>
{
    public void Configure(EntityTypeBuilder<Profile> entity)
    {
        entity.ToTable("Profiles", table =>
        {
            table.HasCheckConstraint(
                "CK_Profiles_DisplayName_Nonblank",
                ProfileTextChecks.Nonblank(nameof(Profile.DisplayName)));
            table.HasCheckConstraint(
                "CK_Profiles_CountryCode_Format",
                ProfileTextChecks.CountryCodeFormat);
            table.HasCheckConstraint(
                "CK_Profiles_CreatedAtUtc_Utc",
                "DATEPART(TZOFFSET, [CreatedAtUtc]) = 0");
            table.HasCheckConstraint(
                "CK_Profiles_UpdatedAtUtc_Utc",
                "DATEPART(TZOFFSET, [UpdatedAtUtc]) = 0");
            table.HasCheckConstraint(
                "CK_Profiles_TimestampOrder",
                "[UpdatedAtUtc] >= [CreatedAtUtc]");
        });

        entity.HasKey(x => x.UserId);

        entity.Property(x => x.UserId)
            .ValueGeneratedNever();

        entity.Property(x => x.DisplayName)
            .HasMaxLength(120)
            .IsRequired();

        entity.Property(x => x.CountryCode)
            .HasMaxLength(2)
            .IsFixedLength()
            .IsRequired();

        entity.Property(x => x.City)
            .HasMaxLength(100)
            .IsRequired(false);

        entity.Property(x => x.Bio)
            .HasMaxLength(500)
            .IsRequired(false);

        entity.Property(x => x.PhotoMediaKey)
            .HasMaxLength(500)
            .IsRequired(false);

        entity.Property(x => x.RowVersion)
            .IsRowVersion();

        entity.Property(x => x.CreatedAtUtc)
            .HasColumnType("datetimeoffset(7)");

        entity.Property(x => x.UpdatedAtUtc)
            .HasColumnType("datetimeoffset(7)");

        entity.HasOne<User>()
            .WithOne()
            .HasForeignKey<Profile>(x => x.UserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
