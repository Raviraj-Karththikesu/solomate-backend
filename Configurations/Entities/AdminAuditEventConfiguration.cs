using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Configurations.Entities;

public class AdminAuditEventConfiguration
    : IEntityTypeConfiguration<AdminAuditEvent>
{
    public void Configure(
        EntityTypeBuilder<AdminAuditEvent> entity)
    {
        entity.ToTable("AdminAuditEvents", table =>
        {
            table.HasCheckConstraint(
                "CK_AdminAuditEvents_Action_Nonblank",
                ProfileTextChecks.Nonblank("Action"));

            table.HasCheckConstraint(
                "CK_AdminAuditEvents_TargetType_Nonblank",
                ProfileTextChecks.Nonblank("TargetType"));

            table.HasCheckConstraint(
                "CK_AdminAuditEvents_CreatedAt_Utc",
                ConnectMeSql.Utc("CreatedAt"));
        });

        entity.HasKey(x => x.AuditId);

        entity.Property(x => x.Action)
            .IsUnicode(false)
            .HasMaxLength(80)
            .UseCollation(ConnectMeSql.BinaryCollation)
            .IsRequired();

        entity.Property(x => x.TargetType)
            .IsUnicode(false)
            .HasMaxLength(40)
            .UseCollation(ConnectMeSql.BinaryCollation)
            .IsRequired();

        entity.Property(x => x.CreatedAt)
            .HasColumnType("datetimeoffset(7)");

        entity.Property(x => x.CorrelationId)
            .HasMaxLength(100);

        entity.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.ActorUserId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasIndex(x => new
        {
            x.CreatedAt,
            x.AuditId
        });

        entity.HasIndex(x => new
        {
            x.ActorUserId,
            x.CreatedAt,
            x.AuditId
        });

        entity.HasIndex(x => new
        {
            x.Action,
            x.CreatedAt,
            x.AuditId
        });

        entity.HasIndex(x => new
        {
            x.TargetType,
            x.TargetId,
            x.CreatedAt,
            x.AuditId
        });
    }
}
