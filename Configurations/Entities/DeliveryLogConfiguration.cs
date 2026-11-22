using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Solo_Mate_backend.Configurations;
using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Configurations.Entities;

public sealed class DeliveryLogConfiguration
    : IEntityTypeConfiguration<DeliveryLog>
{
    public void Configure(EntityTypeBuilder<DeliveryLog> entity)
    {
        const string terminalStatuses =
            "'ProviderAccepted','FailedTransient'," +
            "'UnknownOutcome','Failed','Suppressed','Expired'";

        const string allStatuses =
            "'Pending','RetryPending','Sending'," +
            terminalStatuses;

        const string emptyGuid =
            "'00000000-0000-0000-0000-000000000000'";

        entity.ToTable("DeliveryLogs", table =>
        {
            table.HasCheckConstraint(
                "CK_DeliveryLogs_Status",
                ConnectMeSql.ExactCode("Status", allStatuses));

            table.HasCheckConstraint(
                "CK_DeliveryLogs_AttemptNo",
                "[AttemptNo] BETWEEN 1 AND 4");

            table.HasCheckConstraint(
                "CK_DeliveryLogs_RegistrationContext",
                "([DeviceTokenId] IS NOT NULL AND " +
                "[DeviceTokenId] <> " + emptyGuid + " AND " +
                "[SessionFamilyId] IS NOT NULL AND " +
                "[SessionFamilyId] <> " + emptyGuid + " AND " +
                "[RegistrationGeneration] IS NOT NULL AND " +
                "[RegistrationGeneration] <> " + emptyGuid +
                ") OR " +
                "([DeviceTokenId] IS NULL AND " +
                "[SessionFamilyId] IS NULL AND " +
                "[RegistrationGeneration] IS NULL AND " +
                "[Status] = 'Suppressed' AND [AttemptNo] = 1)");

            table.HasCheckConstraint(
                "CK_DeliveryLogs_Lease",
                "([Status] = 'Sending' AND " +
                "[LeaseOwner] IS NOT NULL AND " +
                "[LeaseOwner] <> " + emptyGuid + " AND " +
                "[LeaseUntil] IS NOT NULL) OR " +
                "([Status] <> 'Sending' AND " +
                "[LeaseOwner] IS NULL AND [LeaseUntil] IS NULL)");

            table.HasCheckConstraint(
                "CK_DeliveryLogs_NextAttempt",
                "([Status] IN ('Pending','RetryPending') AND " +
                "[NextAttemptAt] IS NOT NULL) OR " +
                "([Status] NOT IN ('Pending','RetryPending') AND " +
                "[NextAttemptAt] IS NULL)");

            table.HasCheckConstraint(
                "CK_DeliveryLogs_CompletedAt",
                "([Status] IN (" + terminalStatuses + ") AND " +
                "[CompletedAt] IS NOT NULL) OR " +
                "([Status] NOT IN (" + terminalStatuses + ") AND " +
                "[CompletedAt] IS NULL)");

            table.HasCheckConstraint(
                "CK_DeliveryLogs_ProviderMessageId",
                "[ProviderMessageId] IS NULL OR " +
                "[Status] = 'ProviderAccepted'");

            table.HasCheckConstraint(
                "CK_DeliveryLogs_Utc",
                ConnectMeSql.Utc("CreatedAt") + " AND " +
                ConnectMeSql.Utc("UpdatedAt") + " AND " +
                "([NextAttemptAt] IS NULL OR " +
                ConnectMeSql.Utc("NextAttemptAt") + ") AND " +
                "([CompletedAt] IS NULL OR " +
                ConnectMeSql.Utc("CompletedAt") + ") AND " +
                "([LeaseUntil] IS NULL OR " +
                ConnectMeSql.Utc("LeaseUntil") + ")");

            table.HasCheckConstraint(
                "CK_DeliveryLogs_TimestampOrder",
                "[UpdatedAt] >= [CreatedAt] AND " +
                "([NextAttemptAt] IS NULL OR " +
                "[NextAttemptAt] >= [CreatedAt]) AND " +
                "([LeaseUntil] IS NULL OR " +
                "[LeaseUntil] > [CreatedAt]) AND " +
                "([CompletedAt] IS NULL OR " +
                "([CompletedAt] >= [CreatedAt] AND " +
                "[CompletedAt] <= [UpdatedAt]))");
        });

        entity.HasKey(x => x.DeliveryLogId);

        entity.Property(x => x.Status)
            .IsRequired()
            .HasColumnType("varchar(20)")
            .UseCollation(ConnectMeSql.BinaryCollation);

        entity.Property(x => x.ProviderMessageId)
            .HasColumnType("nvarchar(256)");

        entity.Property(x => x.ErrorCode)
            .HasColumnType("varchar(80)")
            .UseCollation(ConnectMeSql.BinaryCollation);

        entity.Property(x => x.CreatedAt)
            .HasColumnType("datetimeoffset(7)");

        entity.Property(x => x.UpdatedAt)
            .HasColumnType("datetimeoffset(7)");

        entity.Property(x => x.NextAttemptAt)
            .HasColumnType("datetimeoffset(7)");

        entity.Property(x => x.CompletedAt)
            .HasColumnType("datetimeoffset(7)");

        entity.Property(x => x.LeaseUntil)
            .HasColumnType("datetimeoffset(7)");

        entity.Property(x => x.RowVersion)
            .IsRowVersion();

        entity.HasOne<Notification>()
            .WithMany()
            .HasForeignKey(x => new
            {
                x.NotificationId,
                x.RecipientUserId
            })
            .HasPrincipalKey(x => new
            {
                x.NotificationId,
                x.RecipientUserId
            })
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasOne<DeviceToken>()
            .WithMany()
            .HasForeignKey(x => x.DeviceTokenId)
            .OnDelete(DeleteBehavior.Restrict);

        entity.HasIndex(x => new
        {
            x.NotificationId,
            x.DeviceTokenId,
            x.AttemptNo
        })
        .IsUnique()
        .HasFilter("[DeviceTokenId] IS NOT NULL");

        entity.HasIndex(x => x.NotificationId)
            .IsUnique()
            .HasFilter("[DeviceTokenId] IS NULL");

        entity.HasIndex(x => new
        {
            x.Status,
            x.NextAttemptAt
        });

        entity.HasIndex(x => new
        {
            x.Status,
            x.LeaseUntil
        });

        entity.HasIndex(x => new
        {
            x.DeviceTokenId,
            x.RegistrationGeneration
        });
    }
}
