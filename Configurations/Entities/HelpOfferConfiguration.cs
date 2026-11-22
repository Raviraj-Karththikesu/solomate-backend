using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Configurations.Entities;

public sealed class HelpOfferConfiguration
    : IEntityTypeConfiguration<HelpOffer>
{
    public void Configure(
        EntityTypeBuilder<HelpOffer> entity)
    {
        entity.ToTable("HelpOffers", table =>
        {
            table.HasCheckConstraint(
                "CK_HelpOffers_Status",
                "[Status] BETWEEN 1 AND 5");

            table.HasCheckConstraint(
                "CK_HelpOffers_MatchingRound",
                "[MatchingRound] > 0");

            table.HasCheckConstraint(
                "CK_HelpOffers_Expiry",
                "[ExpiresAt] > [CreatedAt]");

            table.HasCheckConstraint(
                "CK_HelpOffers_Response",
                "([Status] = 1 AND [RespondedAt] IS NULL) OR " +
                "([Status] IN (2, 3) AND [RespondedAt] IS NOT NULL) OR " +
                "[Status] IN (4, 5)");

            table.HasCheckConstraint(
                "CK_HelpOffers_Utc",
                "DATEPART(TZOFFSET, [CreatedAt]) = 0 AND " +
                "DATEPART(TZOFFSET, [ExpiresAt]) = 0 AND " +
                "DATEPART(TZOFFSET, [UpdatedAt]) = 0 AND " +
                "([RespondedAt] IS NULL OR " +
                "DATEPART(TZOFFSET, [RespondedAt]) = 0)");

            table.HasCheckConstraint(
                "CK_HelpOffers_TimestampOrder",
                "[UpdatedAt] >= [CreatedAt] AND " +
                "([RespondedAt] IS NULL OR " +
                "([RespondedAt] >= [CreatedAt] AND " +
                "[RespondedAt] <= [UpdatedAt]))");

            table.HasCheckConstraint(
                "CK_HelpOffers_AcceptanceDeadline",
                "[Status] <> 2 OR " +
                "([RespondedAt] IS NOT NULL AND " +
                "[RespondedAt] < [ExpiresAt])");
        });

        entity.HasKey(x => x.Id);

        entity.Property(x => x.Id)
            .ValueGeneratedNever();

        entity.HasAlternateKey(x => new
        {
            x.Id,
            x.HelpRequestId
        });

        entity.HasAlternateKey(x => new
        {
            x.Id,
            x.HelpRequestId,
            x.HelperUserId
        });

        entity.Property(x => x.Status)
            .HasConversion<int>()
            .IsRequired();

        entity.Property(x => x.CreatedAt)
            .HasColumnType("datetimeoffset(7)");

        entity.Property(x => x.ExpiresAt)
            .HasColumnType("datetimeoffset(7)");

        entity.Property(x => x.RespondedAt)
            .HasColumnType("datetimeoffset(7)");

        entity.Property(x => x.UpdatedAt)
            .HasColumnType("datetimeoffset(7)");

        entity.Property(x => x.RowVersion)
            .IsRowVersion();

        entity.HasOne<HelpRequest>()
            .WithMany()
            .HasForeignKey(x => x.HelpRequestId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.HelperUserId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasIndex(x => new
        {
            x.HelpRequestId,
            x.Status
        });

        entity.HasIndex(x => new
        {
            x.HelperUserId,
            x.Status,
            x.ExpiresAt
        });

        entity.HasIndex(x => new
        {
            x.Status,
            x.ExpiresAt
        });

        entity.HasIndex(x => new
        {
            x.HelpRequestId,
            x.HelperUserId,
            x.Status
        });

        entity.HasIndex(x => new
        {
            x.HelpRequestId,
            x.HelperUserId
        })
        .HasDatabaseName("UX_HelpOffers_PendingRequestHelper")
        .IsUnique()
        .HasFilter("[Status] = 1");
    }
}
