using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Configurations.Entities;

public class ProviderProfileConfiguration
    : IEntityTypeConfiguration<ProviderProfile>
{
    public void Configure(EntityTypeBuilder<ProviderProfile> entity)
    {
        entity.ToTable("ProviderProfiles", table =>
        {
            table.HasCheckConstraint(
                "CK_ProviderProfiles_BusinessName_Nonblank",
                ProfileTextChecks.Nonblank("BusinessName"));

            table.HasCheckConstraint(
                "CK_ProviderProfiles_Status",
                ConnectMeSql.ExactCode(
                    "Status",
                    "'Draft', 'PendingReview', 'Approved', 'ChangesRequested', 'Rejected', 'Suspended'"));

            table.HasCheckConstraint(
                "CK_ProviderProfiles_SubmittedAt_Utc",
                ConnectMeSql.Utc("SubmittedAt"));

            table.HasCheckConstraint(
                "CK_ProviderProfiles_UpdatedAt_Utc",
                ConnectMeSql.Utc("UpdatedAt"));

            table.HasCheckConstraint(
                "CK_ProviderProfiles_TimestampOrder",
                "[SubmittedAt] IS NULL OR [UpdatedAt] >= [SubmittedAt]");
        });

        entity.HasKey(x => x.ProviderId);

        entity.Property(x => x.BusinessName)
            .HasMaxLength(150)
            .IsRequired();

        entity.Property(x => x.Description)
            .HasMaxLength(2000);

        entity.Property(x => x.LocationLabel)
            .HasMaxLength(200);

        entity.Property(x => x.ContactEmail)
            .HasMaxLength(256);

        entity.Property(x => x.ContactPhone)
            .IsUnicode(false)
            .HasMaxLength(30);

        entity.HasOne<ServiceCategory>()
            .WithMany()
            .HasForeignKey(x => x.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.Property(x => x.Status)
            .IsUnicode(false)
            .HasMaxLength(20)
            .UseCollation(ConnectMeSql.BinaryCollation)
            .HasDefaultValue("Draft")
            .IsRequired();

        entity.Property(x => x.SubmittedAt)
            .HasColumnType("datetimeoffset(7)");

        entity.Property(x => x.UpdatedAt)
            .HasColumnType("datetimeoffset(7)");

        entity.Property(x => x.RowVersion)
            .IsRowVersion();

        entity.HasOne<User>()
            .WithOne()
            .HasForeignKey<ProviderProfile>(x => x.OwnerUserId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasIndex(x => x.OwnerUserId)
            .IsUnique();

        entity.HasIndex(x => new
        {
            x.Status,
            x.UpdatedAt,
            x.ProviderId
        });
    }
}
