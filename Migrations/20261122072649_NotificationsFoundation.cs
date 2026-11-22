using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Solo_Mate_backend.Migrations
{
    /// <inheritdoc />
    public partial class NotificationsFoundation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DeviceTokens",
                columns: table => new
                {
                    DeviceTokenId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SessionFamilyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RegistrationGeneration = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InstallationId = table.Column<string>(type: "nvarchar(128)", nullable: false, collation: "Latin1_General_100_BIN2"),
                    Platform = table.Column<string>(type: "varchar(10)", nullable: false, collation: "Latin1_General_100_BIN2"),
                    ProtectedToken = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                    TokenHash = table.Column<byte[]>(type: "varbinary(32)", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: false),
                    LastSeenAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DeviceTokens", x => x.DeviceTokenId);
                    table.CheckConstraint("CK_DeviceTokens_InstallationId", "[InstallationId] COLLATE Latin1_General_100_BIN2 LIKE (N'%[^' + NCHAR(9) + N'-' + NCHAR(13) + N' ' + NCHAR(133) + NCHAR(160) + NCHAR(5760) + NCHAR(8192) + N'-' + NCHAR(8202) + NCHAR(8232) + NCHAR(8233) + NCHAR(8239) + NCHAR(8287) + NCHAR(12288) + N']%') AND DATALENGTH([InstallationId]) = DATALENGTH(RTRIM([InstallationId]))");
                    table.CheckConstraint("CK_DeviceTokens_Platform", "[Platform] IN ('android') AND DATALENGTH([Platform]) = LEN([Platform])");
                    table.CheckConstraint("CK_DeviceTokens_ProtectedToken", "DATALENGTH([ProtectedToken]) > 0");
                    table.CheckConstraint("CK_DeviceTokens_RegistrationGeneration", "[RegistrationGeneration] <> '00000000-0000-0000-0000-000000000000'");
                    table.CheckConstraint("CK_DeviceTokens_SessionFamilyId", "[SessionFamilyId] <> '00000000-0000-0000-0000-000000000000'");
                    table.CheckConstraint("CK_DeviceTokens_TimestampOrder", "[LastSeenAt] >= [CreatedAt] AND [UpdatedAt] >= [CreatedAt]");
                    table.CheckConstraint("CK_DeviceTokens_TokenHashLength", "DATALENGTH([TokenHash]) = 32");
                    table.CheckConstraint("CK_DeviceTokens_Utc", "DATEPART(TZOFFSET, [CreatedAt]) = 0 AND DATEPART(TZOFFSET, [LastSeenAt]) = 0 AND DATEPART(TZOFFSET, [UpdatedAt]) = 0");
                    table.ForeignKey(
                        name: "FK_DeviceTokens_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "NotificationPreferences",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PushEnabled = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    ConnectMePush = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    ChatPush = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    HelpMePush = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    Version = table.Column<int>(type: "int", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NotificationPreferences", x => x.UserId);
                    table.CheckConstraint("CK_NotificationPreferences_Utc", "DATEPART(TZOFFSET, [UpdatedAt]) = 0");
                    table.CheckConstraint("CK_NotificationPreferences_Version", "[Version] > 0");
                    table.ForeignKey(
                        name: "FK_NotificationPreferences_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "OutboxEvents",
                columns: table => new
                {
                    EventId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SchemaVersion = table.Column<int>(type: "int", nullable: false),
                    EventType = table.Column<string>(type: "varchar(80)", nullable: false, collation: "Latin1_General_100_BIN2"),
                    AggregateType = table.Column<string>(type: "varchar(40)", nullable: false, collation: "Latin1_General_100_BIN2"),
                    AggregateId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ActorUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RecipientUserIdsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    DataJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    OccurredAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: false),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: false),
                    ProcessingStatus = table.Column<string>(type: "varchar(20)", nullable: false, defaultValue: "Pending", collation: "Latin1_General_100_BIN2"),
                    RetryCount = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    NextAttemptAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: true),
                    LeaseOwner = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LeaseUntil = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: true),
                    ProcessedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: true),
                    FailureCode = table.Column<string>(type: "varchar(80)", nullable: true, collation: "Latin1_General_100_BIN2"),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OutboxEvents", x => x.EventId);
                    table.CheckConstraint("CK_OutboxEvents_AggregateId", "[AggregateId] <> '00000000-0000-0000-0000-000000000000'");
                    table.CheckConstraint("CK_OutboxEvents_AggregateType", "[AggregateType] COLLATE Latin1_General_100_BIN2 LIKE (N'%[^' + NCHAR(9) + N'-' + NCHAR(13) + N' ' + NCHAR(133) + NCHAR(160) + NCHAR(5760) + NCHAR(8192) + N'-' + NCHAR(8202) + NCHAR(8232) + NCHAR(8233) + NCHAR(8239) + NCHAR(8287) + NCHAR(12288) + N']%')");
                    table.CheckConstraint("CK_OutboxEvents_EventType", "[EventType] COLLATE Latin1_General_100_BIN2 LIKE (N'%[^' + NCHAR(9) + N'-' + NCHAR(13) + N' ' + NCHAR(133) + NCHAR(160) + NCHAR(5760) + NCHAR(8192) + N'-' + NCHAR(8202) + NCHAR(8232) + NCHAR(8233) + NCHAR(8239) + NCHAR(8287) + NCHAR(12288) + N']%')");
                    table.CheckConstraint("CK_OutboxEvents_Expiry", "[ExpiresAt] > [OccurredAt]");
                    table.CheckConstraint("CK_OutboxEvents_FailureCode", "([ProcessingStatus] <> 'Quarantined' OR [FailureCode] IS NOT NULL) AND ([FailureCode] IS NULL OR ([FailureCode] COLLATE Latin1_General_100_BIN2 LIKE (N'%[^' + NCHAR(9) + N'-' + NCHAR(13) + N' ' + NCHAR(133) + NCHAR(160) + NCHAR(5760) + NCHAR(8192) + N'-' + NCHAR(8202) + NCHAR(8232) + NCHAR(8233) + NCHAR(8239) + NCHAR(8287) + NCHAR(12288) + N']%')))");
                    table.CheckConstraint("CK_OutboxEvents_Json", "ISJSON([RecipientUserIdsJson]) = 1 AND ISJSON([DataJson]) = 1");
                    table.CheckConstraint("CK_OutboxEvents_Lease", "([ProcessingStatus] = 'Processing' AND [LeaseOwner] IS NOT NULL AND [LeaseOwner] <> '00000000-0000-0000-0000-000000000000' AND [LeaseUntil] IS NOT NULL) OR ([ProcessingStatus] <> 'Processing' AND [LeaseOwner] IS NULL AND [LeaseUntil] IS NULL)");
                    table.CheckConstraint("CK_OutboxEvents_NextAttempt", "([ProcessingStatus] = 'Pending' AND [NextAttemptAt] IS NOT NULL) OR ([ProcessingStatus] <> 'Pending' AND [NextAttemptAt] IS NULL)");
                    table.CheckConstraint("CK_OutboxEvents_ProcessedAt", "([ProcessingStatus] = 'Processed' AND [ProcessedAt] IS NOT NULL) OR ([ProcessingStatus] <> 'Processed' AND [ProcessedAt] IS NULL)");
                    table.CheckConstraint("CK_OutboxEvents_ProcessingStatus", "[ProcessingStatus] IN ('Pending','Processing','Processed','Quarantined') AND DATALENGTH([ProcessingStatus]) = LEN([ProcessingStatus])");
                    table.CheckConstraint("CK_OutboxEvents_RetryCount", "[RetryCount] BETWEEN 0 AND 3");
                    table.CheckConstraint("CK_OutboxEvents_SchemaVersion", "[SchemaVersion] > 0");
                    table.CheckConstraint("CK_OutboxEvents_TimestampOrder", "[UpdatedAt] >= [CreatedAt] AND ([NextAttemptAt] IS NULL OR [NextAttemptAt] >= [CreatedAt]) AND ([LeaseUntil] IS NULL OR [LeaseUntil] > [CreatedAt]) AND ([ProcessedAt] IS NULL OR ([ProcessedAt] >= [CreatedAt] AND [ProcessedAt] <= [UpdatedAt]))");
                    table.CheckConstraint("CK_OutboxEvents_Utc", "DATEPART(TZOFFSET, [OccurredAt]) = 0 AND DATEPART(TZOFFSET, [ExpiresAt]) = 0 AND DATEPART(TZOFFSET, [CreatedAt]) = 0 AND DATEPART(TZOFFSET, [UpdatedAt]) = 0 AND ([NextAttemptAt] IS NULL OR DATEPART(TZOFFSET, [NextAttemptAt]) = 0) AND ([LeaseUntil] IS NULL OR DATEPART(TZOFFSET, [LeaseUntil]) = 0) AND ([ProcessedAt] IS NULL OR DATEPART(TZOFFSET, [ProcessedAt]) = 0)");
                    table.ForeignKey(
                        name: "FK_OutboxEvents_Users_ActorUserId",
                        column: x => x.ActorUserId,
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Notifications",
                columns: table => new
                {
                    NotificationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EventId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RecipientUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Category = table.Column<string>(type: "varchar(30)", nullable: false, collation: "Latin1_General_100_BIN2"),
                    Summary = table.Column<string>(type: "nvarchar(250)", nullable: false),
                    TargetType = table.Column<string>(type: "varchar(40)", nullable: false, collation: "Latin1_General_100_BIN2"),
                    TargetId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    InboxSequence = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: false),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: false),
                    ReadAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Notifications", x => x.NotificationId);
                    table.UniqueConstraint("AK_Notifications_NotificationId_RecipientUserId", x => new { x.NotificationId, x.RecipientUserId });
                    table.CheckConstraint("CK_Notifications_Category", "[Category] COLLATE Latin1_General_100_BIN2 LIKE (N'%[^' + NCHAR(9) + N'-' + NCHAR(13) + N' ' + NCHAR(133) + NCHAR(160) + NCHAR(5760) + NCHAR(8192) + N'-' + NCHAR(8202) + NCHAR(8232) + NCHAR(8233) + NCHAR(8239) + NCHAR(8287) + NCHAR(12288) + N']%')");
                    table.CheckConstraint("CK_Notifications_InboxSequence", "[InboxSequence] > 0");
                    table.CheckConstraint("CK_Notifications_ReadAt", "[ReadAt] IS NULL OR [ReadAt] >= [CreatedAt]");
                    table.CheckConstraint("CK_Notifications_Summary", "[Summary] COLLATE Latin1_General_100_BIN2 LIKE (N'%[^' + NCHAR(9) + N'-' + NCHAR(13) + N' ' + NCHAR(133) + NCHAR(160) + NCHAR(5760) + NCHAR(8192) + N'-' + NCHAR(8202) + NCHAR(8232) + NCHAR(8233) + NCHAR(8239) + NCHAR(8287) + NCHAR(12288) + N']%')");
                    table.CheckConstraint("CK_Notifications_TargetId", "[TargetId] <> '00000000-0000-0000-0000-000000000000'");
                    table.CheckConstraint("CK_Notifications_TargetType", "[TargetType] COLLATE Latin1_General_100_BIN2 LIKE (N'%[^' + NCHAR(9) + N'-' + NCHAR(13) + N' ' + NCHAR(133) + NCHAR(160) + NCHAR(5760) + NCHAR(8192) + N'-' + NCHAR(8202) + NCHAR(8232) + NCHAR(8233) + NCHAR(8239) + NCHAR(8287) + NCHAR(12288) + N']%')");
                    table.CheckConstraint("CK_Notifications_Utc", "DATEPART(TZOFFSET, [CreatedAt]) = 0 AND DATEPART(TZOFFSET, [ExpiresAt]) = 0 AND ([ReadAt] IS NULL OR DATEPART(TZOFFSET, [ReadAt]) = 0)");
                    table.ForeignKey(
                        name: "FK_Notifications_OutboxEvents_EventId",
                        column: x => x.EventId,
                        principalTable: "OutboxEvents",
                        principalColumn: "EventId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Notifications_Users_RecipientUserId",
                        column: x => x.RecipientUserId,
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DeliveryLogs",
                columns: table => new
                {
                    DeliveryLogId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    NotificationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RecipientUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DeviceTokenId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SessionFamilyId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RegistrationGeneration = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    AttemptNo = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "varchar(20)", nullable: false, collation: "Latin1_General_100_BIN2"),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: false),
                    NextAttemptAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: true),
                    CompletedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: true),
                    LeaseOwner = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LeaseUntil = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: true),
                    ProviderMessageId = table.Column<string>(type: "nvarchar(256)", nullable: true),
                    ErrorCode = table.Column<string>(type: "varchar(80)", nullable: true, collation: "Latin1_General_100_BIN2"),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DeliveryLogs", x => x.DeliveryLogId);
                    table.CheckConstraint("CK_DeliveryLogs_AttemptNo", "[AttemptNo] BETWEEN 1 AND 4");
                    table.CheckConstraint("CK_DeliveryLogs_CompletedAt", "([Status] IN ('ProviderAccepted','FailedTransient','UnknownOutcome','Failed','Suppressed','Expired') AND [CompletedAt] IS NOT NULL) OR ([Status] NOT IN ('ProviderAccepted','FailedTransient','UnknownOutcome','Failed','Suppressed','Expired') AND [CompletedAt] IS NULL)");
                    table.CheckConstraint("CK_DeliveryLogs_Lease", "([Status] = 'Sending' AND [LeaseOwner] IS NOT NULL AND [LeaseOwner] <> '00000000-0000-0000-0000-000000000000' AND [LeaseUntil] IS NOT NULL) OR ([Status] <> 'Sending' AND [LeaseOwner] IS NULL AND [LeaseUntil] IS NULL)");
                    table.CheckConstraint("CK_DeliveryLogs_NextAttempt", "([Status] IN ('Pending','RetryPending') AND [NextAttemptAt] IS NOT NULL) OR ([Status] NOT IN ('Pending','RetryPending') AND [NextAttemptAt] IS NULL)");
                    table.CheckConstraint("CK_DeliveryLogs_ProviderMessageId", "[ProviderMessageId] IS NULL OR [Status] = 'ProviderAccepted'");
                    table.CheckConstraint("CK_DeliveryLogs_RegistrationContext", "([DeviceTokenId] IS NOT NULL AND [DeviceTokenId] <> '00000000-0000-0000-0000-000000000000' AND [SessionFamilyId] IS NOT NULL AND [SessionFamilyId] <> '00000000-0000-0000-0000-000000000000' AND [RegistrationGeneration] IS NOT NULL AND [RegistrationGeneration] <> '00000000-0000-0000-0000-000000000000') OR ([DeviceTokenId] IS NULL AND [SessionFamilyId] IS NULL AND [RegistrationGeneration] IS NULL AND [Status] = 'Suppressed' AND [AttemptNo] = 1)");
                    table.CheckConstraint("CK_DeliveryLogs_Status", "[Status] IN ('Pending','RetryPending','Sending','ProviderAccepted','FailedTransient','UnknownOutcome','Failed','Suppressed','Expired') AND DATALENGTH([Status]) = LEN([Status])");
                    table.CheckConstraint("CK_DeliveryLogs_TimestampOrder", "[UpdatedAt] >= [CreatedAt] AND ([NextAttemptAt] IS NULL OR [NextAttemptAt] >= [CreatedAt]) AND ([LeaseUntil] IS NULL OR [LeaseUntil] > [CreatedAt]) AND ([CompletedAt] IS NULL OR ([CompletedAt] >= [CreatedAt] AND [CompletedAt] <= [UpdatedAt]))");
                    table.CheckConstraint("CK_DeliveryLogs_Utc", "DATEPART(TZOFFSET, [CreatedAt]) = 0 AND DATEPART(TZOFFSET, [UpdatedAt]) = 0 AND ([NextAttemptAt] IS NULL OR DATEPART(TZOFFSET, [NextAttemptAt]) = 0) AND ([CompletedAt] IS NULL OR DATEPART(TZOFFSET, [CompletedAt]) = 0) AND ([LeaseUntil] IS NULL OR DATEPART(TZOFFSET, [LeaseUntil]) = 0)");
                    table.ForeignKey(
                        name: "FK_DeliveryLogs_DeviceTokens_DeviceTokenId",
                        column: x => x.DeviceTokenId,
                        principalTable: "DeviceTokens",
                        principalColumn: "DeviceTokenId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DeliveryLogs_Notifications_NotificationId_RecipientUserId",
                        columns: x => new { x.NotificationId, x.RecipientUserId },
                        principalTable: "Notifications",
                        principalColumns: new[] { "NotificationId", "RecipientUserId" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryLogs_DeviceTokenId_RegistrationGeneration",
                table: "DeliveryLogs",
                columns: new[] { "DeviceTokenId", "RegistrationGeneration" });

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryLogs_NotificationId",
                table: "DeliveryLogs",
                column: "NotificationId",
                unique: true,
                filter: "[DeviceTokenId] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryLogs_NotificationId_DeviceTokenId_AttemptNo",
                table: "DeliveryLogs",
                columns: new[] { "NotificationId", "DeviceTokenId", "AttemptNo" },
                unique: true,
                filter: "[DeviceTokenId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryLogs_NotificationId_RecipientUserId",
                table: "DeliveryLogs",
                columns: new[] { "NotificationId", "RecipientUserId" });

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryLogs_Status_LeaseUntil",
                table: "DeliveryLogs",
                columns: new[] { "Status", "LeaseUntil" });

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryLogs_Status_NextAttemptAt",
                table: "DeliveryLogs",
                columns: new[] { "Status", "NextAttemptAt" });

            migrationBuilder.CreateIndex(
                name: "IX_DeviceTokens_InstallationId",
                table: "DeviceTokens",
                column: "InstallationId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DeviceTokens_TokenHash",
                table: "DeviceTokens",
                column: "TokenHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DeviceTokens_UserId_IsActive",
                table: "DeviceTokens",
                columns: new[] { "UserId", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_DeviceTokens_UserId_SessionFamilyId",
                table: "DeviceTokens",
                columns: new[] { "UserId", "SessionFamilyId" });

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_EventId_RecipientUserId",
                table: "Notifications",
                columns: new[] { "EventId", "RecipientUserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_InboxSequence",
                table: "Notifications",
                column: "InboxSequence",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_RecipientUserId_InboxSequence",
                table: "Notifications",
                columns: new[] { "RecipientUserId", "InboxSequence" });

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_RecipientUserId_ReadAt_InboxSequence",
                table: "Notifications",
                columns: new[] { "RecipientUserId", "ReadAt", "InboxSequence" });

            migrationBuilder.CreateIndex(
                name: "IX_OutboxEvents_ActorUserId",
                table: "OutboxEvents",
                column: "ActorUserId");

            migrationBuilder.CreateIndex(
                name: "IX_OutboxEvents_AggregateType_AggregateId_OccurredAt",
                table: "OutboxEvents",
                columns: new[] { "AggregateType", "AggregateId", "OccurredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_OutboxEvents_ProcessingStatus_LeaseUntil",
                table: "OutboxEvents",
                columns: new[] { "ProcessingStatus", "LeaseUntil" });

            migrationBuilder.CreateIndex(
                name: "IX_OutboxEvents_ProcessingStatus_NextAttemptAt",
                table: "OutboxEvents",
                columns: new[] { "ProcessingStatus", "NextAttemptAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DeliveryLogs");

            migrationBuilder.DropTable(
                name: "NotificationPreferences");

            migrationBuilder.DropTable(
                name: "DeviceTokens");

            migrationBuilder.DropTable(
                name: "Notifications");

            migrationBuilder.DropTable(
                name: "OutboxEvents");
        }
    }
}
