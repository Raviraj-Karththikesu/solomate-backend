using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Solo_Mate_backend.Configurations;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Configurations.Entities;

public sealed class DeviceTokenConfiguration
    : IEntityTypeConfiguration<DeviceToken>
{
    public void Configure(EntityTypeBuilder<DeviceToken> entity)
    {
        entity.ToTable("DeviceTokens", table =>
        {
            table.HasCheckConstraint(
                "CK_DeviceTokens_InstallationId",
                ProfileTextChecks.Nonblank("InstallationId") +
                " AND DATALENGTH([InstallationId]) = " +
                "DATALENGTH(RTRIM([InstallationId]))");

            table.HasCheckConstraint(
                "CK_DeviceTokens_Platform",
                ConnectMeSql.ExactCode("Platform", "'android'"));

            table.HasCheckConstraint(
                "CK_DeviceTokens_TokenHashLength",
                "DATALENGTH([TokenHash]) = 32");

            table.HasCheckConstraint(
                "CK_DeviceTokens_ProtectedToken",
                "DATALENGTH([ProtectedToken]) > 0");

            table.HasCheckConstraint(
                "CK_DeviceTokens_SessionFamilyId",
                "[SessionFamilyId] <> " +
                "'00000000-0000-0000-0000-000000000000'");

            table.HasCheckConstraint(
                "CK_DeviceTokens_RegistrationGeneration",
                "[RegistrationGeneration] <> " +
                "'00000000-0000-0000-0000-000000000000'");

            table.HasCheckConstraint(
                "CK_DeviceTokens_Utc",
                ConnectMeSql.Utc("CreatedAt") + " AND " +
                ConnectMeSql.Utc("LastSeenAt") + " AND " +
                ConnectMeSql.Utc("UpdatedAt"));

            table.HasCheckConstraint(
                "CK_DeviceTokens_TimestampOrder",
                "[LastSeenAt] >= [CreatedAt] AND " +
                "[UpdatedAt] >= [CreatedAt]");
        });

        entity.HasKey(x => x.DeviceTokenId);

        entity.Property(x => x.InstallationId)
            .IsRequired()
            .HasColumnType("nvarchar(128)")
            .UseCollation(ConnectMeSql.BinaryCollation);

        entity.Property(x => x.Platform)
            .IsRequired()
            .HasColumnType("varchar(10)")
            .UseCollation(ConnectMeSql.BinaryCollation);

        entity.Property(x => x.ProtectedToken)
            .IsRequired()
            .HasColumnType("varbinary(max)");

        entity.Property(x => x.TokenHash)
            .IsRequired()
            .HasColumnType("varbinary(32)");

        entity.Property(x => x.IsActive)
            .HasDefaultValue(false);

        entity.Property(x => x.CreatedAt)
            .HasColumnType("datetimeoffset(7)");

        entity.Property(x => x.LastSeenAt)
            .HasColumnType("datetimeoffset(7)");

        entity.Property(x => x.UpdatedAt)
            .HasColumnType("datetimeoffset(7)");

        entity.Property(x => x.RowVersion)
            .IsRowVersion();

        entity.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasIndex(x => x.InstallationId)
            .IsUnique();

        entity.HasIndex(x => x.TokenHash)
            .IsUnique();

        entity.HasIndex(x => new
        {
            x.UserId,
            x.IsActive
        });

        entity.HasIndex(x => new
        {
            x.UserId,
            x.SessionFamilyId
        });
    }
}
