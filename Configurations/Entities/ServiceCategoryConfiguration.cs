using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Configurations.Entities;

public class ServiceCategoryConfiguration
    : IEntityTypeConfiguration<ServiceCategory>
{
    public void Configure(EntityTypeBuilder<ServiceCategory> entity)
    {
        entity.ToTable("ServiceCategories", table =>
        {
            table.HasCheckConstraint(
                "CK_ServiceCategories_Name_Nonblank",
                ProfileTextChecks.Nonblank("Name"));

            table.HasCheckConstraint(
                "CK_ServiceCategories_Slug_Format",
                "DATALENGTH([Slug]) > 0 AND " +
                "DATALENGTH([Slug]) = LEN([Slug]) AND " +
                "[Slug] NOT LIKE '%[^a-z0-9-]%' AND " +
                "[Slug] NOT LIKE '-%' AND " +
                "[Slug] NOT LIKE '%-' AND " +
                "[Slug] NOT LIKE '%--%'");

            table.HasCheckConstraint(
                "CK_ServiceCategories_CreatedAt_Utc",
                ConnectMeSql.Utc("CreatedAt"));

            table.HasCheckConstraint(
                "CK_ServiceCategories_UpdatedAt_Utc",
                ConnectMeSql.Utc("UpdatedAt"));

            table.HasCheckConstraint(
                "CK_ServiceCategories_TimestampOrder",
                "[UpdatedAt] >= [CreatedAt]");
        });

        entity.HasKey(x => x.CategoryId);

        entity.Property(x => x.Name)
            .HasMaxLength(100)
            .IsRequired();

        entity.Property(x => x.Slug)
            .IsUnicode(false)
            .HasMaxLength(100)
            .UseCollation(ConnectMeSql.BinaryCollation)
            .IsRequired();

        entity.Property(x => x.IsActive)
            .HasDefaultValue(false);

        entity.Property(x => x.SafetyRuleCode)
            .IsUnicode(false)
            .HasMaxLength(50)
            .UseCollation(ConnectMeSql.BinaryCollation);

        entity.Property(x => x.CreatedAt)
            .HasColumnType("datetimeoffset(7)");

        entity.Property(x => x.UpdatedAt)
            .HasColumnType("datetimeoffset(7)");

        entity.Property(x => x.RowVersion)
            .IsRowVersion();

        entity.HasIndex(x => x.Slug)
            .IsUnique();

        entity.HasIndex(x => new
        {
            x.IsActive,
            x.Name,
            x.CategoryId
        });
    }
}
