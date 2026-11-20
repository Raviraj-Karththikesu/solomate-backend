using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Configurations.Entities;

public class AuthAuditEventConfiguration
    : IEntityTypeConfiguration<AuthAuditEvent>
{
    public void Configure(EntityTypeBuilder<AuthAuditEvent> entity)
    {
        entity.ToTable("AuthAuditEvents");

        entity.HasKey(auditEvent => auditEvent.EventId);

        entity.Property(auditEvent => auditEvent.EventType)
            .IsRequired()
            .HasMaxLength(100);

        entity.Property(auditEvent => auditEvent.Result)
            .IsRequired()
            .HasMaxLength(50);

        entity.HasOne<User>()
            .WithMany()
            .HasForeignKey(auditEvent => auditEvent.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasIndex(auditEvent => new
        {
            auditEvent.UserId,
            auditEvent.CreatedAt
        });

        entity.HasIndex(auditEvent => new
        {
            auditEvent.EventType,
            auditEvent.CreatedAt
        });
    }
}
