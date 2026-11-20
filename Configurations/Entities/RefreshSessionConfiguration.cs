using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Configurations.Entities;

public class RefreshSessionConfiguration
    : IEntityTypeConfiguration<RefreshSession>
{
    public void Configure(EntityTypeBuilder<RefreshSession> entity)
    {
        entity.ToTable("RefreshSessions", table =>
        {
            table.HasCheckConstraint(
                "CK_RefreshSessions_TokenHash_Length",
                "DATALENGTH([TokenHash]) = 32");
            table.HasCheckConstraint(
                "CK_RefreshSessions_NotSelfReplaced",
                "[ReplacedBySessionId] IS NULL OR " +
                "[ReplacedBySessionId] <> [SessionId]");
        });

        entity.HasKey(session => session.SessionId);

        entity.HasAlternateKey(session => new
        {
            session.SessionId,
            session.UserId,
            session.TokenFamilyId
        });

        entity.Property(session => session.TokenHash)
            .IsRequired()
            .HasColumnType("varbinary(32)");

        entity.Property(session => session.DeviceMeta)
            .HasMaxLength(512);

        entity.Property(session => session.RowVersion)
            .IsRowVersion();

        entity.HasOne<User>()
            .WithMany()
            .HasForeignKey(session => session.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne<RefreshSession>()
            .WithOne()
            .HasForeignKey<RefreshSession>(session => new
            {
                session.ReplacedBySessionId,
                session.UserId,
                session.TokenFamilyId
            })
            .HasPrincipalKey<RefreshSession>(session => new
            {
                session.SessionId,
                session.UserId,
                session.TokenFamilyId
            })
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasIndex(session => session.TokenHash)
            .IsUnique();

        entity.HasIndex(session => session.TokenFamilyId);

        entity.HasIndex(session => new
        {
            session.UserId,
            session.RevokedAt,
            session.ExpiresAt
        });
    }
}
