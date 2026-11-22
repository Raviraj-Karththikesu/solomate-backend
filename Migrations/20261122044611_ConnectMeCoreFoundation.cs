using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Solo_Mate_backend.Migrations
{
    /// <inheritdoc />
    public partial class ConnectMeCoreFoundation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Blocks",
                columns: table => new
                {
                    BlockId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BlockerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BlockedId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Blocks", x => x.BlockId);
                    table.CheckConstraint("CK_Blocks_CreatedAt_Utc", "DATEPART(TZOFFSET, [CreatedAt]) = 0");
                    table.CheckConstraint("CK_Blocks_DifferentUsers", "[BlockerId] <> [BlockedId]");
                    table.ForeignKey(
                        name: "FK_Blocks_Users_BlockedId",
                        column: x => x.BlockedId,
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Blocks_Users_BlockerId",
                        column: x => x.BlockerId,
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ConnectionRequests",
                columns: table => new
                {
                    RequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SenderId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RecipientId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PairKey = table.Column<string>(type: "char(73)", unicode: false, fixedLength: true, maxLength: 73, nullable: false, computedColumnSql: "CONVERT(char(73), CASE WHEN LOWER(CONVERT(char(36), [SenderId]) COLLATE Latin1_General_100_BIN2) < LOWER(CONVERT(char(36), [RecipientId]) COLLATE Latin1_General_100_BIN2) THEN LOWER(CONVERT(char(36), [SenderId]) COLLATE Latin1_General_100_BIN2) + '|' + LOWER(CONVERT(char(36), [RecipientId]) COLLATE Latin1_General_100_BIN2) ELSE LOWER(CONVERT(char(36), [RecipientId]) COLLATE Latin1_General_100_BIN2) + '|' + LOWER(CONVERT(char(36), [SenderId]) COLLATE Latin1_General_100_BIN2) END) COLLATE Latin1_General_100_BIN2", stored: true),
                    Status = table.Column<string>(type: "varchar(16)", unicode: false, maxLength: 16, nullable: false, defaultValue: "Pending", collation: "Latin1_General_100_BIN2"),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: false),
                    RespondedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConnectionRequests", x => x.RequestId);
                    table.CheckConstraint("CK_ConnectionRequests_CreatedAt_Utc", "DATEPART(TZOFFSET, [CreatedAt]) = 0");
                    table.CheckConstraint("CK_ConnectionRequests_DifferentUsers", "[SenderId] <> [RecipientId]");
                    table.CheckConstraint("CK_ConnectionRequests_RespondedAt_Utc", "DATEPART(TZOFFSET, [RespondedAt]) = 0");
                    table.CheckConstraint("CK_ConnectionRequests_ResponseState", "([Status] = 'Pending' AND [RespondedAt] IS NULL) OR ([Status] <> 'Pending' AND [RespondedAt] IS NOT NULL)");
                    table.CheckConstraint("CK_ConnectionRequests_ResponseTime", "[RespondedAt] >= [CreatedAt]");
                    table.CheckConstraint("CK_ConnectionRequests_Status", "[Status] IN ('Pending', 'Accepted', 'Declined', 'Cancelled') AND DATALENGTH([Status]) = LEN([Status])");
                    table.ForeignKey(
                        name: "FK_ConnectionRequests_Users_RecipientId",
                        column: x => x.RecipientId,
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ConnectionRequests_Users_SenderId",
                        column: x => x.SenderId,
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Connections",
                columns: table => new
                {
                    ConnectionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserLowId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserHighId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AcceptedRequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false, collation: "Latin1_General_100_BIN2"),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: false),
                    LastMessageSequence = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L),
                    LastChangeSequence = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Connections", x => x.ConnectionId);
                    table.CheckConstraint("CK_Connections_CanonicalPair", "LOWER(CONVERT(char(36), [UserLowId]) COLLATE Latin1_General_100_BIN2) < LOWER(CONVERT(char(36), [UserHighId]) COLLATE Latin1_General_100_BIN2)");
                    table.CheckConstraint("CK_Connections_ChangeSequence", "[LastChangeSequence] >= 0");
                    table.CheckConstraint("CK_Connections_CreatedAt_Utc", "DATEPART(TZOFFSET, [CreatedAt]) = 0");
                    table.CheckConstraint("CK_Connections_MessageSequence", "[LastMessageSequence] >= 0");
                    table.CheckConstraint("CK_Connections_Status", "[Status] IN ('Active', 'Disconnected') AND DATALENGTH([Status]) = LEN([Status])");
                    table.ForeignKey(
                        name: "FK_Connections_ConnectionRequests_AcceptedRequestId",
                        column: x => x.AcceptedRequestId,
                        principalTable: "ConnectionRequests",
                        principalColumn: "RequestId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Connections_Users_UserHighId",
                        column: x => x.UserHighId,
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Connections_Users_UserLowId",
                        column: x => x.UserLowId,
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ConversationPreferences",
                columns: table => new
                {
                    ConnectionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IsPinned = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    PinnedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: true),
                    IsMuted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    IsArchived = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    MarkedUnread = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    HiddenFromInbox = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    LastClearedSequence = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConversationPreferences", x => new { x.ConnectionId, x.UserId });
                    table.CheckConstraint("CK_ConversationPreferences_Cutoff", "[LastClearedSequence] >= 0");
                    table.CheckConstraint("CK_ConversationPreferences_Pin", "([IsPinned] = 1 AND [PinnedAt] IS NOT NULL) OR ([IsPinned] = 0 AND [PinnedAt] IS NULL)");
                    table.CheckConstraint("CK_ConversationPreferences_PinnedAt_Utc", "DATEPART(TZOFFSET, [PinnedAt]) = 0");
                    table.CheckConstraint("CK_ConversationPreferences_UpdatedAt_Utc", "DATEPART(TZOFFSET, [UpdatedAt]) = 0");
                    table.ForeignKey(
                        name: "FK_ConversationPreferences_Connections_ConnectionId",
                        column: x => x.ConnectionId,
                        principalTable: "Connections",
                        principalColumn: "ConnectionId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ConversationPreferences_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Messages",
                columns: table => new
                {
                    MessageId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ConnectionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SenderId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClientMessageId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequestHash = table.Column<byte[]>(type: "varbinary(32)", maxLength: 32, nullable: false),
                    Sequence = table.Column<long>(type: "bigint", nullable: false),
                    Kind = table.Column<string>(type: "varchar(16)", unicode: false, maxLength: 16, nullable: false, collation: "Latin1_General_100_BIN2"),
                    Text = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    PayloadJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    SentAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: false),
                    EditedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: true),
                    ReplyToMessageId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DeletedForEveryoneAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: true),
                    IsForwarded = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Messages", x => x.MessageId);
                    table.UniqueConstraint("AK_Messages_ConnectionId_MessageId", x => new { x.ConnectionId, x.MessageId });
                    table.CheckConstraint("CK_Messages_Content", "([DeletedForEveryoneAt] IS NOT NULL AND [Text] IS NULL AND [PayloadJson] IS NULL) OR ([DeletedForEveryoneAt] IS NULL AND (([Kind] = 'Text' AND [Text] IS NOT NULL AND [Text] COLLATE Latin1_General_100_BIN2 LIKE (N'%[^' + NCHAR(9) + N'-' + NCHAR(13) + N' ' + NCHAR(133) + NCHAR(160) + NCHAR(5760) + NCHAR(8192) + N'-' + NCHAR(8202) + NCHAR(8232) + NCHAR(8233) + NCHAR(8239) + NCHAR(8287) + NCHAR(12288) + N']%') AND [PayloadJson] IS NULL) OR ([Kind] IN ('Image', 'Pdf') AND [PayloadJson] IS NULL) OR ([Kind] IN ('Location', 'Contact') AND [PayloadJson] IS NOT NULL)))");
                    table.CheckConstraint("CK_Messages_DeletedForEveryoneAt_Utc", "DATEPART(TZOFFSET, [DeletedForEveryoneAt]) = 0");
                    table.CheckConstraint("CK_Messages_DeletionTime", "[DeletedForEveryoneAt] >= [SentAt] AND ([EditedAt] IS NULL OR [DeletedForEveryoneAt] >= [EditedAt])");
                    table.CheckConstraint("CK_Messages_EditedAt_Utc", "DATEPART(TZOFFSET, [EditedAt]) = 0");
                    table.CheckConstraint("CK_Messages_EditTime", "[EditedAt] >= [SentAt]");
                    table.CheckConstraint("CK_Messages_Kind", "[Kind] IN ('Text', 'Image', 'Pdf', 'Location', 'Contact') AND DATALENGTH([Kind]) = LEN([Kind])");
                    table.CheckConstraint("CK_Messages_PayloadJson", "ISJSON([PayloadJson]) = 1");
                    table.CheckConstraint("CK_Messages_Reply", "[ReplyToMessageId] <> [MessageId]");
                    table.CheckConstraint("CK_Messages_RequestHash_Length", "DATALENGTH([RequestHash]) = 32");
                    table.CheckConstraint("CK_Messages_SentAt_Utc", "DATEPART(TZOFFSET, [SentAt]) = 0");
                    table.CheckConstraint("CK_Messages_Sequence", "[Sequence] > 0");
                    table.ForeignKey(
                        name: "FK_Messages_Connections_ConnectionId",
                        column: x => x.ConnectionId,
                        principalTable: "Connections",
                        principalColumn: "ConnectionId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Messages_Messages_ConnectionId_ReplyToMessageId",
                        columns: x => new { x.ConnectionId, x.ReplyToMessageId },
                        principalTable: "Messages",
                        principalColumns: new[] { "ConnectionId", "MessageId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Messages_Users_SenderId",
                        column: x => x.SenderId,
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Attachments",
                columns: table => new
                {
                    AttachmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MessageId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UploaderId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ConnectionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StorageKey = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    OriginalName = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    MimeType = table.Column<string>(type: "varchar(127)", unicode: false, maxLength: 127, nullable: false),
                    SizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    Status = table.Column<string>(type: "varchar(16)", unicode: false, maxLength: 16, nullable: false, defaultValue: "Pending", collation: "Latin1_General_100_BIN2"),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: false),
                    RevokedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Attachments", x => x.AttachmentId);
                    table.CheckConstraint("CK_Attachments_CreatedAt_Utc", "DATEPART(TZOFFSET, [CreatedAt]) = 0");
                    table.CheckConstraint("CK_Attachments_MimeType_Nonblank", "[MimeType] COLLATE Latin1_General_100_BIN2 LIKE (N'%[^' + NCHAR(9) + N'-' + NCHAR(13) + N' ' + NCHAR(133) + NCHAR(160) + NCHAR(5760) + NCHAR(8192) + N'-' + NCHAR(8202) + NCHAR(8232) + NCHAR(8233) + NCHAR(8239) + NCHAR(8287) + NCHAR(12288) + N']%')");
                    table.CheckConstraint("CK_Attachments_OriginalName_Nonblank", "[OriginalName] COLLATE Latin1_General_100_BIN2 LIKE (N'%[^' + NCHAR(9) + N'-' + NCHAR(13) + N' ' + NCHAR(133) + NCHAR(160) + NCHAR(5760) + NCHAR(8192) + N'-' + NCHAR(8202) + NCHAR(8232) + NCHAR(8233) + NCHAR(8239) + NCHAR(8287) + NCHAR(12288) + N']%')");
                    table.CheckConstraint("CK_Attachments_RevocationTime", "[RevokedAt] >= [CreatedAt]");
                    table.CheckConstraint("CK_Attachments_RevokedAt_Utc", "DATEPART(TZOFFSET, [RevokedAt]) = 0");
                    table.CheckConstraint("CK_Attachments_SizeBytes", "[SizeBytes] > 0");
                    table.CheckConstraint("CK_Attachments_Status", "[Status] IN ('Pending', 'Ready', 'Rejected') AND DATALENGTH([Status]) = LEN([Status])");
                    table.CheckConstraint("CK_Attachments_StorageKey_Nonblank", "[StorageKey] COLLATE Latin1_General_100_BIN2 LIKE (N'%[^' + NCHAR(9) + N'-' + NCHAR(13) + N' ' + NCHAR(133) + NCHAR(160) + NCHAR(5760) + NCHAR(8192) + N'-' + NCHAR(8202) + NCHAR(8232) + NCHAR(8233) + NCHAR(8239) + NCHAR(8287) + NCHAR(12288) + N']%')");
                    table.ForeignKey(
                        name: "FK_Attachments_Connections_ConnectionId",
                        column: x => x.ConnectionId,
                        principalTable: "Connections",
                        principalColumn: "ConnectionId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Attachments_Messages_ConnectionId_MessageId",
                        columns: x => new { x.ConnectionId, x.MessageId },
                        principalTable: "Messages",
                        principalColumns: new[] { "ConnectionId", "MessageId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Attachments_Users_UploaderId",
                        column: x => x.UploaderId,
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ChangeFeeds",
                columns: table => new
                {
                    ChangeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ConnectionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AudienceUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ChangeSequence = table.Column<long>(type: "bigint", nullable: false),
                    EventType = table.Column<string>(type: "varchar(40)", unicode: false, maxLength: 40, nullable: false, collation: "Latin1_General_100_BIN2"),
                    MessageId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PayloadJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChangeFeeds", x => x.ChangeId);
                    table.CheckConstraint("CK_ChangeFeeds_CreatedAt_Utc", "DATEPART(TZOFFSET, [CreatedAt]) = 0");
                    table.CheckConstraint("CK_ChangeFeeds_EventType", "[EventType] COLLATE Latin1_General_100_BIN2 LIKE (N'%[^' + NCHAR(9) + N'-' + NCHAR(13) + N' ' + NCHAR(133) + NCHAR(160) + NCHAR(5760) + NCHAR(8192) + N'-' + NCHAR(8202) + NCHAR(8232) + NCHAR(8233) + NCHAR(8239) + NCHAR(8287) + NCHAR(12288) + N']%') AND [EventType] NOT LIKE '%[^ -~]%'");
                    table.CheckConstraint("CK_ChangeFeeds_PayloadJson", "ISJSON([PayloadJson]) = 1");
                    table.CheckConstraint("CK_ChangeFeeds_Sequence", "[ChangeSequence] > 0");
                    table.ForeignKey(
                        name: "FK_ChangeFeeds_Connections_ConnectionId",
                        column: x => x.ConnectionId,
                        principalTable: "Connections",
                        principalColumn: "ConnectionId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChangeFeeds_Messages_ConnectionId_MessageId",
                        columns: x => new { x.ConnectionId, x.MessageId },
                        principalTable: "Messages",
                        principalColumns: new[] { "ConnectionId", "MessageId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChangeFeeds_Users_AudienceUserId",
                        column: x => x.AudienceUserId,
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MessageReceipts",
                columns: table => new
                {
                    MessageId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RecipientId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DeliveredAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: true),
                    ReadAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MessageReceipts", x => new { x.MessageId, x.RecipientId });
                    table.CheckConstraint("CK_MessageReceipts_DeliveredAt_Utc", "DATEPART(TZOFFSET, [DeliveredAt]) = 0");
                    table.CheckConstraint("CK_MessageReceipts_ReadAt_Utc", "DATEPART(TZOFFSET, [ReadAt]) = 0");
                    table.CheckConstraint("CK_MessageReceipts_ReadTime", "[ReadAt] IS NULL OR ([DeliveredAt] IS NOT NULL AND [ReadAt] >= [DeliveredAt])");
                    table.ForeignKey(
                        name: "FK_MessageReceipts_Messages_MessageId",
                        column: x => x.MessageId,
                        principalTable: "Messages",
                        principalColumn: "MessageId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MessageReceipts_Users_RecipientId",
                        column: x => x.RecipientId,
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MessageVisibilities",
                columns: table => new
                {
                    MessageId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    HiddenAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MessageVisibilities", x => new { x.MessageId, x.UserId });
                    table.CheckConstraint("CK_MessageVisibilities_HiddenAt_Utc", "DATEPART(TZOFFSET, [HiddenAt]) = 0");
                    table.ForeignKey(
                        name: "FK_MessageVisibilities_Messages_MessageId",
                        column: x => x.MessageId,
                        principalTable: "Messages",
                        principalColumn: "MessageId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MessageVisibilities_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "MutationOperations",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OperationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OperationType = table.Column<string>(type: "varchar(32)", unicode: false, maxLength: 32, nullable: false, collation: "Latin1_General_100_BIN2"),
                    ConnectionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TargetMessageId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RequestHash = table.Column<byte[]>(type: "varbinary(32)", maxLength: 32, nullable: false),
                    FixedCutoffSequence = table.Column<long>(type: "bigint", nullable: true),
                    ResultJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MutationOperations", x => new { x.UserId, x.OperationId });
                    table.CheckConstraint("CK_MutationOperations_CreatedAt_Utc", "DATEPART(TZOFFSET, [CreatedAt]) = 0");
                    table.CheckConstraint("CK_MutationOperations_Cutoff", "[FixedCutoffSequence] >= 0");
                    table.CheckConstraint("CK_MutationOperations_OperationType", "[OperationType] COLLATE Latin1_General_100_BIN2 LIKE (N'%[^' + NCHAR(9) + N'-' + NCHAR(13) + N' ' + NCHAR(133) + NCHAR(160) + NCHAR(5760) + NCHAR(8192) + N'-' + NCHAR(8202) + NCHAR(8232) + NCHAR(8233) + NCHAR(8239) + NCHAR(8287) + NCHAR(12288) + N']%') AND [OperationType] NOT LIKE '%[^ -~]%'");
                    table.CheckConstraint("CK_MutationOperations_RequestHash_Length", "DATALENGTH([RequestHash]) = 32");
                    table.CheckConstraint("CK_MutationOperations_ResultJson", "ISJSON([ResultJson]) = 1");
                    table.ForeignKey(
                        name: "FK_MutationOperations_Connections_ConnectionId",
                        column: x => x.ConnectionId,
                        principalTable: "Connections",
                        principalColumn: "ConnectionId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MutationOperations_Messages_ConnectionId_TargetMessageId",
                        columns: x => new { x.ConnectionId, x.TargetMessageId },
                        principalTable: "Messages",
                        principalColumns: new[] { "ConnectionId", "MessageId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MutationOperations_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Attachments_ConnectionId_MessageId",
                table: "Attachments",
                columns: new[] { "ConnectionId", "MessageId" });

            migrationBuilder.CreateIndex(
                name: "IX_Attachments_Status_CreatedAt",
                table: "Attachments",
                columns: new[] { "Status", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Attachments_UploaderId",
                table: "Attachments",
                column: "UploaderId");

            migrationBuilder.CreateIndex(
                name: "IX_Blocks_BlockedId_BlockerId",
                table: "Blocks",
                columns: new[] { "BlockedId", "BlockerId" });

            migrationBuilder.CreateIndex(
                name: "IX_Blocks_BlockerId_BlockedId",
                table: "Blocks",
                columns: new[] { "BlockerId", "BlockedId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ChangeFeeds_AudienceUserId",
                table: "ChangeFeeds",
                column: "AudienceUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ChangeFeeds_ConnectionId_ChangeSequence",
                table: "ChangeFeeds",
                columns: new[] { "ConnectionId", "ChangeSequence" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ChangeFeeds_ConnectionId_MessageId",
                table: "ChangeFeeds",
                columns: new[] { "ConnectionId", "MessageId" });

            migrationBuilder.CreateIndex(
                name: "IX_ConnectionRequests_PairKey",
                table: "ConnectionRequests",
                column: "PairKey",
                unique: true,
                filter: "[Status] = 'Pending'");

            migrationBuilder.CreateIndex(
                name: "IX_ConnectionRequests_RecipientId_Status_CreatedAt_RequestId",
                table: "ConnectionRequests",
                columns: new[] { "RecipientId", "Status", "CreatedAt", "RequestId" });

            migrationBuilder.CreateIndex(
                name: "IX_ConnectionRequests_SenderId_Status_CreatedAt_RequestId",
                table: "ConnectionRequests",
                columns: new[] { "SenderId", "Status", "CreatedAt", "RequestId" });

            migrationBuilder.CreateIndex(
                name: "IX_Connections_AcceptedRequestId",
                table: "Connections",
                column: "AcceptedRequestId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Connections_UserHighId_UserLowId",
                table: "Connections",
                columns: new[] { "UserHighId", "UserLowId" });

            migrationBuilder.CreateIndex(
                name: "IX_Connections_UserLowId_UserHighId",
                table: "Connections",
                columns: new[] { "UserLowId", "UserHighId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ConversationPreferences_UserId_ConnectionId",
                table: "ConversationPreferences",
                columns: new[] { "UserId", "ConnectionId" });

            migrationBuilder.CreateIndex(
                name: "IX_MessageReceipts_RecipientId",
                table: "MessageReceipts",
                column: "RecipientId");

            migrationBuilder.CreateIndex(
                name: "IX_Messages_ConnectionId_ReplyToMessageId",
                table: "Messages",
                columns: new[] { "ConnectionId", "ReplyToMessageId" });

            migrationBuilder.CreateIndex(
                name: "IX_Messages_ConnectionId_Sequence",
                table: "Messages",
                columns: new[] { "ConnectionId", "Sequence" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Messages_SenderId_ClientMessageId",
                table: "Messages",
                columns: new[] { "SenderId", "ClientMessageId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MessageVisibilities_UserId",
                table: "MessageVisibilities",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_MutationOperations_ConnectionId_TargetMessageId",
                table: "MutationOperations",
                columns: new[] { "ConnectionId", "TargetMessageId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Attachments");

            migrationBuilder.DropTable(
                name: "Blocks");

            migrationBuilder.DropTable(
                name: "ChangeFeeds");

            migrationBuilder.DropTable(
                name: "ConversationPreferences");

            migrationBuilder.DropTable(
                name: "MessageReceipts");

            migrationBuilder.DropTable(
                name: "MessageVisibilities");

            migrationBuilder.DropTable(
                name: "MutationOperations");

            migrationBuilder.DropTable(
                name: "Messages");

            migrationBuilder.DropTable(
                name: "Connections");

            migrationBuilder.DropTable(
                name: "ConnectionRequests");
        }
    }
}
