using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Configurations.Entities;

public class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> entity)
    {
        entity.ToTable("Users");

        entity.HasKey(u => u.UserId);

        entity.Property(u => u.FullName)
            .IsRequired()
            .HasMaxLength(150);

        entity.Property(u => u.Email)
            .IsRequired()
            .HasMaxLength(256);

        entity.HasIndex(u => u.Email)
            .IsUnique();

        entity.Property(u => u.NormalizedEmail)
            .HasMaxLength(256)
            .HasComputedColumnSql(
                "UPPER(LTRIM(RTRIM([Email])))",
                stored: true);

        entity.HasIndex(u => u.NormalizedEmail)
            .IsUnique();

        entity.Property(u => u.PhoneNumber)
            .HasMaxLength(20);

        entity.Property(u => u.PasswordHash)
            .HasMaxLength(512);

        entity.Property(u => u.Role)
            .HasConversion<string>()
            .HasMaxLength(30)
            .IsRequired();

        entity.Property(u => u.RowVersion)
            .IsRowVersion();
    }
}
