using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Configurations.Entities;

public class UserPreferenceConfiguration : IEntityTypeConfiguration<UserPreference>
{
    public void Configure(EntityTypeBuilder<UserPreference> entity)
    {
        entity.ToTable("UserPreferences", table =>
        {
            table.HasCheckConstraint(
                "CK_UserPreferences_ThemeMode_Allowed",
                "[ThemeMode] COLLATE Latin1_General_100_BIN2 IN (N'Light', N'Dark', N'System') AND DATALENGTH([ThemeMode]) = 2 * LEN([ThemeMode])");
            table.HasCheckConstraint(
                "CK_UserPreferences_UpdatedAtUtc_Utc",
                "DATEPART(TZOFFSET, [UpdatedAtUtc]) = 0");
        });

        entity.HasKey(x => x.UserId);

        entity.Property(x => x.UserId)
            .ValueGeneratedNever();

        entity.Property(x => x.ThemeMode)
            .HasMaxLength(20)
            .IsRequired();

        entity.Property(x => x.LanguageCode)
            .HasMaxLength(10)
            .IsRequired();

        entity.Property(x => x.HelpingModeEnabled)
            .HasDefaultValue(false)
            .IsRequired();

        entity.Property(x => x.UpdatedAtUtc)
            .HasColumnType("datetimeoffset(7)");

        entity.HasOne<User>()
            .WithOne()
            .HasForeignKey<UserPreference>(x => x.UserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
