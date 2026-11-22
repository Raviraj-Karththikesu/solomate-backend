using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Solo_Mate_backend.Configurations;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Configurations.Entities;

public sealed class HelperSkillConfiguration
    : IEntityTypeConfiguration<HelperSkill>
{
    public void Configure(
        EntityTypeBuilder<HelperSkill> entity)
    {
        entity.ToTable("HelperSkills", table =>
        {
            table.HasCheckConstraint(
                "CK_HelperSkills_CategoryCode",
                ProfileTextChecks.Nonblank("CategoryCode") +
                " AND DATALENGTH([CategoryCode]) = " +
                "DATALENGTH(RTRIM([CategoryCode]))");

            table.HasCheckConstraint(
                "CK_HelperSkills_CreatedAt_Utc",
                "DATEPART(TZOFFSET, [CreatedAt]) = 0");
        });

        entity.HasKey(x => new
        {
            x.HelperUserId,
            x.CategoryCode
        });

        entity.Property(x => x.CategoryCode)
            .HasMaxLength(50)
            .UseCollation("Latin1_General_100_BIN2")
            .IsRequired();

        entity.Property(x => x.CreatedAt)
            .HasColumnType("datetimeoffset(7)");

        entity.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.HelperUserId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasIndex(x => new
        {
            x.CategoryCode,
            x.HelperUserId
        });
    }
}
