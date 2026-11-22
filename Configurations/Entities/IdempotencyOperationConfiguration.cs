using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Configurations.Entities;

public sealed class IdempotencyOperationConfiguration
    : IEntityTypeConfiguration<IdempotencyOperation>
{
    public void Configure(
        EntityTypeBuilder<IdempotencyOperation> entity)
    {
        entity.ToTable("IdempotencyOperations", table =>
        {
            table.HasCheckConstraint(
                "CK_IdempotencyOperations_ActorUserId",
                "[ActorUserId] <> " +
                "'00000000-0000-0000-0000-000000000000'");

            table.HasCheckConstraint(
                "CK_IdempotencyOperations_OperationName",
                ProfileTextChecks.Nonblank("OperationName") +
                " AND DATALENGTH([OperationName]) = " +
                "DATALENGTH(RTRIM([OperationName]))");

            table.HasCheckConstraint(
                "CK_IdempotencyOperations_IdempotencyKey",
                ProfileTextChecks.Nonblank("IdempotencyKey") +
                " AND DATALENGTH([IdempotencyKey]) = " +
                "DATALENGTH(RTRIM([IdempotencyKey]))");

            table.HasCheckConstraint(
                "CK_IdempotencyOperations_RequestHash",
                "DATALENGTH([RequestHash]) = 32");

            table.HasCheckConstraint(
                "CK_IdempotencyOperations_ResultResourceId",
                "[ResultResourceId] <> " +
                "'00000000-0000-0000-0000-000000000000'");

            table.HasCheckConstraint(
                "CK_IdempotencyOperations_ResultJson",
                "ISJSON([ResultJson]) = 1");

            table.HasCheckConstraint(
                "CK_IdempotencyOperations_CreatedAt_Utc",
                "DATEPART(TZOFFSET, [CreatedAt]) = 0");
        });

        entity.HasKey(x => new
        {
            x.ActorUserId,
            x.OperationName,
            x.IdempotencyKey
        });

        entity.Property(x => x.OperationName)
            .HasColumnType("varchar(100)")
            .UseCollation("Latin1_General_100_BIN2")
            .IsRequired();

        entity.Property(x => x.IdempotencyKey)
            .HasColumnType("nvarchar(128)")
            .UseCollation("Latin1_General_100_BIN2")
            .IsRequired();

        entity.Property(x => x.RequestHash)
            .HasColumnType("varbinary(32)")
            .HasMaxLength(32)
            .IsRequired();

        entity.Property(x => x.ResultJson)
            .HasColumnType("nvarchar(max)")
            .IsRequired();

        entity.Property(x => x.CreatedAt)
            .HasColumnType("datetimeoffset(7)");

        entity.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.ActorUserId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasIndex(x => x.CreatedAt);
    }
}
