using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Configurations.Entities;

public class BlockConfiguration : IEntityTypeConfiguration<Block>
{
    public void Configure(EntityTypeBuilder<Block> entity)
    {
        entity.ToTable("Blocks", table =>
        {
            table.HasCheckConstraint(
                "CK_Blocks_DifferentUsers",
                "[BlockerId] <> [BlockedId]");
            table.HasCheckConstraint(
                "CK_Blocks_CreatedAt_Utc",
                ConnectMeSql.Utc("CreatedAt"));
        });

        entity.HasKey(x => x.BlockId);

        entity.Property(x => x.CreatedAt)
            .HasColumnType("datetimeoffset(7)");

        entity.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.BlockerId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.BlockedId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasIndex(x => new { x.BlockerId, x.BlockedId })
            .IsUnique();

        entity.HasIndex(x => new { x.BlockedId, x.BlockerId });
    }
}
