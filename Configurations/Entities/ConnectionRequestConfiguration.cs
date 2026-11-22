using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Configurations.Entities;

public class ConnectionRequestConfiguration : IEntityTypeConfiguration<ConnectionRequest>
{
    public void Configure(EntityTypeBuilder<ConnectionRequest> entity)
    {
        entity.ToTable("ConnectionRequests", table =>
        {
            table.HasCheckConstraint(
                "CK_ConnectionRequests_DifferentUsers",
                "[SenderId] <> [RecipientId]");
            table.HasCheckConstraint(
                "CK_ConnectionRequests_Status",
                ConnectMeSql.ExactCode("Status", "'Pending', 'Accepted', 'Declined', 'Cancelled'"));
            table.HasCheckConstraint(
                "CK_ConnectionRequests_ResponseState",
                "([Status] = 'Pending' AND [RespondedAt] IS NULL) OR " +
                "([Status] <> 'Pending' AND [RespondedAt] IS NOT NULL)");
            table.HasCheckConstraint(
                "CK_ConnectionRequests_ResponseTime",
                "[RespondedAt] >= [CreatedAt]");
            table.HasCheckConstraint(
                "CK_ConnectionRequests_CreatedAt_Utc",
                ConnectMeSql.Utc("CreatedAt"));
            table.HasCheckConstraint(
                "CK_ConnectionRequests_RespondedAt_Utc",
                ConnectMeSql.Utc("RespondedAt"));
        });

        entity.HasKey(x => x.RequestId);

        entity.Property(x => x.PairKey)
            .HasColumnType("char(73)")
            .IsUnicode(false)
            .IsFixedLength()
            .HasMaxLength(73)
            .HasComputedColumnSql(ConnectMeSql.RequestPairKey(), stored: true);

        entity.Property(x => x.Status)
            .IsUnicode(false)
            .HasMaxLength(16)
            .UseCollation(ConnectMeSql.BinaryCollation)
            .IsRequired()
            .HasDefaultValue("Pending");

        entity.Property(x => x.CreatedAt)
            .HasColumnType("datetimeoffset(7)");

        entity.Property(x => x.RespondedAt)
            .HasColumnType("datetimeoffset(7)");

        entity.Property(x => x.RowVersion)
            .IsRowVersion();

        entity.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.SenderId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.RecipientId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasIndex(x => x.PairKey)
            .IsUnique()
            .HasFilter("[Status] = 'Pending'");

        entity.HasIndex(x => new { x.RecipientId, x.Status, x.CreatedAt, x.RequestId });

        entity.HasIndex(x => new { x.SenderId, x.Status, x.CreatedAt, x.RequestId });
    }
}
