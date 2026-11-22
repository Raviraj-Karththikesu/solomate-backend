using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Configurations.Entities;

public class MutationOperationConfiguration : IEntityTypeConfiguration<MutationOperation>
{
    public void Configure(EntityTypeBuilder<MutationOperation> entity)
    {
        entity.ToTable("MutationOperations", table =>
        {
            table.HasCheckConstraint(
                "CK_MutationOperations_OperationType",
                ProfileTextChecks.Nonblank("OperationType") + " AND [OperationType] NOT LIKE '%[^ -~]%'");
            table.HasCheckConstraint(
                "CK_MutationOperations_RequestHash_Length",
                "DATALENGTH([RequestHash]) = 32");
            table.HasCheckConstraint(
                "CK_MutationOperations_Cutoff",
                "[FixedCutoffSequence] >= 0");
            table.HasCheckConstraint(
                "CK_MutationOperations_ResultJson",
                "ISJSON([ResultJson]) = 1");
            table.HasCheckConstraint(
                "CK_MutationOperations_CreatedAt_Utc",
                ConnectMeSql.Utc("CreatedAt"));
        });

        entity.HasKey(x => new { x.UserId, x.OperationId });

        entity.Property(x => x.OperationType)
            .IsUnicode(false)
            .HasMaxLength(32)
            .UseCollation(ConnectMeSql.BinaryCollation)
            .IsRequired();

        entity.Property(x => x.RequestHash)
            .HasColumnType("varbinary(32)")
            .HasMaxLength(32)
            .IsRequired();

        entity.Property(x => x.ResultJson)
            .HasColumnType("nvarchar(max)");

        entity.Property(x => x.CreatedAt)
            .HasColumnType("datetimeoffset(7)");

        entity.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne<Connection>()
            .WithMany()
            .HasForeignKey(x => x.ConnectionId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne<Message>()
            .WithMany()
            .HasForeignKey(x => new { x.ConnectionId, x.TargetMessageId })
            .HasPrincipalKey(x => new { x.ConnectionId, x.MessageId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
