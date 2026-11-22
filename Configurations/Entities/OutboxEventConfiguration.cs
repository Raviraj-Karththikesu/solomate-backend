using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Solo_Mate_backend.Configurations;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Configurations.Entities;

public sealed class OutboxEventConfiguration
    : IEntityTypeConfiguration<OutboxEvent>
{
    public void Configure(EntityTypeBuilder<OutboxEvent> entity)
    {
        entity.ToTable("OutboxEvents", table =>
        {
            table.HasCheckConstraint(
                "CK_OutboxEvents_SchemaVersion",
                "[SchemaVersion] > 0");

            table.HasCheckConstraint(
                "CK_OutboxEvents_EventType",
                ProfileTextChecks.Nonblank("EventType"));

            table.HasCheckConstraint(
                "CK_OutboxEvents_AggregateType",
                ProfileTextChecks.Nonblank("AggregateType"));

            table.HasCheckConstraint(
                "CK_OutboxEvents_AggregateId",
                "[AggregateId] <> " +
                "'00000000-0000-0000-0000-000000000000'");

            table.HasCheckConstraint(
                "CK_OutboxEvents_Json",
                "ISJSON([RecipientUserIdsJson]) = 1 AND " +
                "ISJSON([DataJson]) = 1");

            table.HasCheckConstraint(
                "CK_OutboxEvents_Expiry",
                "[ExpiresAt] > [OccurredAt]");

            table.HasCheckConstraint(
                "CK_OutboxEvents_ProcessingStatus",
                ConnectMeSql.ExactCode(
                    "ProcessingStatus",
                    "'Pending','Processing','Processed','Quarantined'"));

            table.HasCheckConstraint(
                "CK_OutboxEvents_RetryCount",
                "[RetryCount] BETWEEN 0 AND 3");

            table.HasCheckConstraint(
                "CK_OutboxEvents_Lease",
                "([ProcessingStatus] = 'Processing' AND " +
                "[LeaseOwner] IS NOT NULL AND " +
                "[LeaseOwner] <> " +
                "'00000000-0000-0000-0000-000000000000' AND " +
                "[LeaseUntil] IS NOT NULL) OR " +
                "([ProcessingStatus] <> 'Processing' AND " +
                "[LeaseOwner] IS NULL AND [LeaseUntil] IS NULL)");

            table.HasCheckConstraint(
                "CK_OutboxEvents_NextAttempt",
                "([ProcessingStatus] = 'Pending' AND " +
                "[NextAttemptAt] IS NOT NULL) OR " +
                "([ProcessingStatus] <> 'Pending' AND " +
                "[NextAttemptAt] IS NULL)");

            table.HasCheckConstraint(
                "CK_OutboxEvents_ProcessedAt",
                "([ProcessingStatus] = 'Processed' AND " +
                "[ProcessedAt] IS NOT NULL) OR " +
                "([ProcessingStatus] <> 'Processed' AND " +
                "[ProcessedAt] IS NULL)");

            table.HasCheckConstraint(
                "CK_OutboxEvents_FailureCode",
                "([ProcessingStatus] <> 'Quarantined' OR " +
                "[FailureCode] IS NOT NULL) AND " +
                "([FailureCode] IS NULL OR (" +
                ProfileTextChecks.Nonblank("FailureCode") +
                "))");

            table.HasCheckConstraint(
                "CK_OutboxEvents_Utc",
                ConnectMeSql.Utc("OccurredAt") + " AND " +
                ConnectMeSql.Utc("ExpiresAt") + " AND " +
                ConnectMeSql.Utc("CreatedAt") + " AND " +
                ConnectMeSql.Utc("UpdatedAt") + " AND " +
                "([NextAttemptAt] IS NULL OR " +
                ConnectMeSql.Utc("NextAttemptAt") + ") AND " +
                "([LeaseUntil] IS NULL OR " +
                ConnectMeSql.Utc("LeaseUntil") + ") AND " +
                "([ProcessedAt] IS NULL OR " +
                ConnectMeSql.Utc("ProcessedAt") + ")");

            table.HasCheckConstraint(
                "CK_OutboxEvents_TimestampOrder",
                "[UpdatedAt] >= [CreatedAt] AND " +
                "([NextAttemptAt] IS NULL OR " +
                "[NextAttemptAt] >= [CreatedAt]) AND " +
                "([LeaseUntil] IS NULL OR " +
                "[LeaseUntil] > [CreatedAt]) AND " +
                "([ProcessedAt] IS NULL OR " +
                "([ProcessedAt] >= [CreatedAt] AND " +
                "[ProcessedAt] <= [UpdatedAt]))");
        });

        entity.HasKey(x => x.EventId);

        entity.Property(x => x.EventType)
            .IsRequired()
            .HasColumnType("varchar(80)")
            .UseCollation(ConnectMeSql.BinaryCollation);

        entity.Property(x => x.AggregateType)
            .IsRequired()
            .HasColumnType("varchar(40)")
            .UseCollation(ConnectMeSql.BinaryCollation);

        entity.Property(x => x.RecipientUserIdsJson)
            .IsRequired()
            .HasColumnType("nvarchar(max)");

        entity.Property(x => x.DataJson)
            .IsRequired()
            .HasColumnType("nvarchar(max)");

        entity.Property(x => x.ProcessingStatus)
            .IsRequired()
            .HasColumnType("varchar(20)")
            .UseCollation(ConnectMeSql.BinaryCollation)
            .HasDefaultValue("Pending");

        entity.Property(x => x.RetryCount)
            .HasDefaultValue(0);

        entity.Property(x => x.FailureCode)
            .HasColumnType("varchar(80)")
            .UseCollation(ConnectMeSql.BinaryCollation);

        entity.Property(x => x.OccurredAt)
            .HasColumnType("datetimeoffset(7)");

        entity.Property(x => x.ExpiresAt)
            .HasColumnType("datetimeoffset(7)");

        entity.Property(x => x.CreatedAt)
            .HasColumnType("datetimeoffset(7)");

        entity.Property(x => x.UpdatedAt)
            .HasColumnType("datetimeoffset(7)");

        entity.Property(x => x.NextAttemptAt)
            .HasColumnType("datetimeoffset(7)");

        entity.Property(x => x.LeaseUntil)
            .HasColumnType("datetimeoffset(7)");

        entity.Property(x => x.ProcessedAt)
            .HasColumnType("datetimeoffset(7)");

        entity.Property(x => x.RowVersion)
            .IsRowVersion();

        entity.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.ActorUserId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasIndex(x => new
        {
            x.ProcessingStatus,
            x.NextAttemptAt
        });

        entity.HasIndex(x => new
        {
            x.ProcessingStatus,
            x.LeaseUntil
        });

        entity.HasIndex(x => new
        {
            x.AggregateType,
            x.AggregateId,
            x.OccurredAt
        });
    }
}
