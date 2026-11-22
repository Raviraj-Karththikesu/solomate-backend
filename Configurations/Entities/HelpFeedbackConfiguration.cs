using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Configurations.Entities;

public sealed class HelpFeedbackConfiguration
    : IEntityTypeConfiguration<HelpFeedback>
{
    public void Configure(
        EntityTypeBuilder<HelpFeedback> entity)
    {
        entity.ToTable("HelpFeedbacks", table =>
        {
            table.HasCheckConstraint(
                "CK_HelpFeedbacks_Stars",
                "[Stars] BETWEEN 1 AND 5");

            table.HasCheckConstraint(
                "CK_HelpFeedbacks_DifferentUsers",
                "[RaterUserId] <> [HelperUserId]");

            table.HasCheckConstraint(
                "CK_HelpFeedbacks_CreatedAt_Utc",
                "DATEPART(TZOFFSET, [CreatedAt]) = 0");
        });

        entity.HasKey(x => x.Id);

        entity.Property(x => x.Id)
            .ValueGeneratedNever();

        entity.Property(x => x.Comment)
            .HasMaxLength(200)
            .IsRequired(false);

        entity.Property(x => x.CreatedAt)
            .HasColumnType("datetimeoffset(7)");

        entity.HasOne<HelpRequest>()
            .WithMany()
            .HasForeignKey(x => new
            {
                x.HelpRequestId,
                x.RaterUserId
            })
            .HasPrincipalKey(x => new
            {
                x.Id,
                x.RequesterUserId
            })
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne<HelpAssignment>()
            .WithMany()
            .HasForeignKey(x => new
            {
                x.HelpRequestId,
                x.HelperUserId
            })
            .HasPrincipalKey(x => new
            {
                x.HelpRequestId,
                x.HelperUserId
            })
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.RaterUserId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.HelperUserId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasIndex(x => x.HelpRequestId)
            .HasDatabaseName("UX_HelpFeedbacks_HelpRequestId")
            .IsUnique();

        entity.HasIndex(x => new
        {
            x.HelperUserId,
            x.CreatedAt
        });

        entity.HasIndex(x => new
        {
            x.RaterUserId,
            x.CreatedAt
        });
    }
}
