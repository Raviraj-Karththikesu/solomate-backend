using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Configurations.Entities;

public sealed class AccountRestrictionConfiguration
    : IEntityTypeConfiguration<AccountRestriction>
{
    public void Configure(
        EntityTypeBuilder<AccountRestriction> entity)
    {
        entity.ToTable("AccountRestrictions", table =>
        {
            table.HasCheckConstraint(
                "CK_AccountRestrictions_Reason_Nonblank",
                ProfileTextChecks.Nonblank("Reason"));

            table.HasCheckConstraint(
                "CK_AccountRestrictions_DistinctActor",
                "[UserId] <> [AdminUserId]");

            table.HasCheckConstraint(
                "CK_AccountRestrictions_DistinctEndActor",
                "[EndedByAdminUserId] IS NULL OR " +
                "[EndedByAdminUserId] <> [UserId]");

            table.HasCheckConstraint(
                "CK_AccountRestrictions_CreatedAt_Utc",
                "DATEPART(TZOFFSET, [CreatedAt]) = 0");

            table.HasCheckConstraint(
                "CK_AccountRestrictions_EndedAt_Utc",
                "[EndedAt] IS NULL OR " +
                "DATEPART(TZOFFSET, [EndedAt]) = 0");

            table.HasCheckConstraint(
                "CK_AccountRestrictions_EndTime",
                "[EndedAt] IS NULL OR " +
                "[EndedAt] >= [CreatedAt]");

            table.HasCheckConstraint(
                "CK_AccountRestrictions_EndState",
                "([EndedAt] IS NULL AND " +
                "[EndedByAdminUserId] IS NULL AND " +
                "[EndReason] IS NULL) OR " +
                "([EndedAt] IS NOT NULL AND " +
                "[EndedByAdminUserId] IS NOT NULL AND " +
                "[EndReason] IS NOT NULL AND " +
                ProfileTextChecks.Nonblank("EndReason") + ")");
        });

        entity.HasKey(x => x.RestrictionId);

        entity.Property(x => x.Reason)
            .IsRequired()
            .HasMaxLength(1000);

        entity.Property(x => x.EndReason)
            .HasMaxLength(1000);

        entity.Property(x => x.CreatedAt)
            .HasColumnType("datetimeoffset(7)");

        entity.Property(x => x.EndedAt)
            .HasColumnType("datetimeoffset(7)");

        entity.Property(x => x.RowVersion)
            .IsRowVersion();

        entity.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.AdminUserId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.EndedByAdminUserId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasIndex(x => x.UserId)
            .IsUnique()
            .HasFilter("[EndedAt] IS NULL")
            .HasDatabaseName(
                "UX_AccountRestrictions_ActiveUser");

        entity.HasIndex(x => new
        {
            x.UserId,
            x.CreatedAt,
            x.RestrictionId
        });

        entity.HasIndex(x => x.AdminUserId);

        entity.HasIndex(x => x.EndedByAdminUserId);
    }
}
