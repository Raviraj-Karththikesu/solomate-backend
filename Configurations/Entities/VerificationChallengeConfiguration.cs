using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Configurations.Entities;

public class VerificationChallengeConfiguration
    : IEntityTypeConfiguration<VerificationChallenge>
{
    public void Configure(EntityTypeBuilder<VerificationChallenge> entity)
    {
        entity.ToTable("VerificationChallenges", table =>
        {
            table.HasCheckConstraint(
                "CK_VerificationChallenges_CodeVerifierHash_Length",
                "DATALENGTH([CodeVerifierHash]) = 32");
        });

        entity.HasKey(challenge => challenge.ChallengeId);

        entity.Property(challenge => challenge.Purpose)
            .IsRequired()
            .HasMaxLength(50);

        entity.Property(challenge => challenge.Channel)
            .IsRequired()
            .HasMaxLength(30);

        entity.Property(challenge => challenge.DestinationMasked)
            .IsRequired()
            .HasMaxLength(256);

        entity.Property(challenge => challenge.CodeVerifierHash)
            .IsRequired()
            .HasColumnType("varbinary(32)");

        entity.Property(challenge => challenge.RowVersion)
            .IsRowVersion();

        entity.HasOne<User>()
            .WithMany()
            .HasForeignKey(challenge => challenge.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasIndex(challenge => new
        {
            challenge.UserId,
            challenge.Purpose,
            challenge.ConsumedAt,
            challenge.ExpiresAt
        });
    }
}
