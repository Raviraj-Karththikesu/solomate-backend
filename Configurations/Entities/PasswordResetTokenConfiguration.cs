using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Configurations.Entities;

public class PasswordResetTokenConfiguration
    : IEntityTypeConfiguration<PasswordResetToken>
{
    public void Configure(EntityTypeBuilder<PasswordResetToken> entity)
    {
        entity.ToTable("PasswordResetTokens", table =>
        {
            table.HasCheckConstraint(
                "CK_PasswordResetTokens_TokenHash_Length",
                "DATALENGTH([TokenHash]) = 32");
        });

        entity.HasKey(token => token.ResetId);

        entity.Property(token => token.Purpose)
            .IsRequired()
            .HasMaxLength(50);

        entity.Property(token => token.TokenHash)
            .IsRequired()
            .HasColumnType("varbinary(32)");

        entity.Property(token => token.RowVersion)
            .IsRowVersion();

        entity.HasOne<User>()
            .WithMany()
            .HasForeignKey(token => token.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasIndex(token => token.TokenHash)
            .IsUnique();

        entity.HasIndex(token => new
        {
            token.UserId,
            token.Purpose,
            token.UsedAt,
            token.ExpiresAt
        });
    }
}
