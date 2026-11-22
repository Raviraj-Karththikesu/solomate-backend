using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Configurations.Entities;

public class ConnectionConfiguration : IEntityTypeConfiguration<Connection>
{
    public void Configure(EntityTypeBuilder<Connection> entity)
    {
        entity.ToTable("Connections", table =>
        {
            table.HasCheckConstraint(
                "CK_Connections_CanonicalPair",
                $"{ConnectMeSql.GuidText("UserLowId")} < {ConnectMeSql.GuidText("UserHighId")}");
            table.HasCheckConstraint(
                "CK_Connections_Status",
                ConnectMeSql.ExactCode("Status", "'Active', 'Disconnected'"));
            table.HasCheckConstraint(
                "CK_Connections_MessageSequence",
                "[LastMessageSequence] >= 0");
            table.HasCheckConstraint(
                "CK_Connections_ChangeSequence",
                "[LastChangeSequence] >= 0");
            table.HasCheckConstraint(
                "CK_Connections_CreatedAt_Utc",
                ConnectMeSql.Utc("CreatedAt"));
        });

        entity.HasKey(x => x.ConnectionId);

        entity.Property(x => x.Status)
            .IsUnicode(false)
            .HasMaxLength(20)
            .UseCollation(ConnectMeSql.BinaryCollation)
            .IsRequired();

        entity.Property(x => x.CreatedAt)
            .HasColumnType("datetimeoffset(7)");

        entity.Property(x => x.LastMessageSequence)
            .HasDefaultValue(0L);

        entity.Property(x => x.LastChangeSequence)
            .HasDefaultValue(0L);

        entity.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.UserLowId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.UserHighId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne<ConnectionRequest>()
            .WithOne()
            .HasForeignKey<Connection>(x => x.AcceptedRequestId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasIndex(x => new { x.UserLowId, x.UserHighId })
            .IsUnique();

        entity.HasIndex(x => new { x.UserHighId, x.UserLowId });

        entity.HasIndex(x => x.AcceptedRequestId)
            .IsUnique();
    }
}
