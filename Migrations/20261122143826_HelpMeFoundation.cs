using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Solo_Mate_backend.Migrations
{
    /// <inheritdoc />
    public partial class HelpMeFoundation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "HelpingModeEnabled",
                table: "UserPreferences",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "HelperAvailabilities",
                columns: table => new
                {
                    HelperUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IsAvailable = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    Latitude = table.Column<decimal>(type: "decimal(9,6)", precision: 9, scale: 6, nullable: true),
                    Longitude = table.Column<decimal>(type: "decimal(9,6)", precision: 9, scale: 6, nullable: true),
                    LocationCapturedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: true),
                    LastAvailabilityAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: true),
                    LastHeartbeatAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: true),
                    LocationSharingConsent = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HelperAvailabilities", x => x.HelperUserId);
                    table.CheckConstraint("CK_HelperAvailabilities_Latitude", "[Latitude] BETWEEN -90 AND 90");
                    table.CheckConstraint("CK_HelperAvailabilities_LocationSnapshot", "([Latitude] IS NULL AND [Longitude] IS NULL AND [LocationCapturedAt] IS NULL) OR ([Latitude] IS NOT NULL AND [Longitude] IS NOT NULL AND [LocationCapturedAt] IS NOT NULL AND [LocationSharingConsent] = 1)");
                    table.CheckConstraint("CK_HelperAvailabilities_Longitude", "[Longitude] BETWEEN -180 AND 180");
                    table.CheckConstraint("CK_HelperAvailabilities_TimestampOrder", "([LocationCapturedAt] IS NULL OR [LocationCapturedAt] <= [UpdatedAt]) AND ([LastAvailabilityAt] IS NULL OR [LastAvailabilityAt] <= [UpdatedAt]) AND ([LastHeartbeatAt] IS NULL OR [LastHeartbeatAt] <= [UpdatedAt])");
                    table.CheckConstraint("CK_HelperAvailabilities_Utc", "DATEPART(TZOFFSET, [UpdatedAt]) = 0 AND ([LocationCapturedAt] IS NULL OR DATEPART(TZOFFSET, [LocationCapturedAt]) = 0) AND ([LastAvailabilityAt] IS NULL OR DATEPART(TZOFFSET, [LastAvailabilityAt]) = 0) AND ([LastHeartbeatAt] IS NULL OR DATEPART(TZOFFSET, [LastHeartbeatAt]) = 0)");
                    table.ForeignKey(
                        name: "FK_HelperAvailabilities_Users_HelperUserId",
                        column: x => x.HelperUserId,
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "HelperSkills",
                columns: table => new
                {
                    HelperUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CategoryCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, collation: "Latin1_General_100_BIN2"),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HelperSkills", x => new { x.HelperUserId, x.CategoryCode });
                    table.CheckConstraint("CK_HelperSkills_CategoryCode", "[CategoryCode] COLLATE Latin1_General_100_BIN2 LIKE (N'%[^' + NCHAR(9) + N'-' + NCHAR(13) + N' ' + NCHAR(133) + NCHAR(160) + NCHAR(5760) + NCHAR(8192) + N'-' + NCHAR(8202) + NCHAR(8232) + NCHAR(8233) + NCHAR(8239) + NCHAR(8287) + NCHAR(12288) + N']%') AND DATALENGTH([CategoryCode]) = DATALENGTH(RTRIM([CategoryCode]))");
                    table.CheckConstraint("CK_HelperSkills_CreatedAt_Utc", "DATEPART(TZOFFSET, [CreatedAt]) = 0");
                    table.ForeignKey(
                        name: "FK_HelperSkills_Users_HelperUserId",
                        column: x => x.HelperUserId,
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "HelpRequests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RequesterUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CategoryCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, collation: "Latin1_General_100_BIN2"),
                    UrgencyCode = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false, collation: "Latin1_General_100_BIN2"),
                    Details = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    LocationLabel = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Latitude = table.Column<decimal>(type: "decimal(9,6)", precision: 9, scale: 6, nullable: true),
                    Longitude = table.Column<decimal>(type: "decimal(9,6)", precision: 9, scale: 6, nullable: true),
                    LocationCapturedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: true),
                    LocationSharingConsent = table.Column<bool>(type: "bit", nullable: false),
                    IsLocationSharingActive = table.Column<bool>(type: "bit", nullable: false),
                    MatchingRound = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: false),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: true),
                    CompletedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: true),
                    CancelledAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HelpRequests", x => x.Id);
                    table.UniqueConstraint("AK_HelpRequests_Id_RequesterUserId", x => new { x.Id, x.RequesterUserId });
                    table.CheckConstraint("CK_HelpRequests_Cancellation", "([Status] = 7 AND [CancelledAt] IS NOT NULL) OR ([Status] <> 7 AND [CancelledAt] IS NULL)");
                    table.CheckConstraint("CK_HelpRequests_CategoryCode", "[CategoryCode] COLLATE Latin1_General_100_BIN2 LIKE (N'%[^' + NCHAR(9) + N'-' + NCHAR(13) + N' ' + NCHAR(133) + NCHAR(160) + NCHAR(5760) + NCHAR(8192) + N'-' + NCHAR(8202) + NCHAR(8232) + NCHAR(8233) + NCHAR(8239) + NCHAR(8287) + NCHAR(12288) + N']%') AND DATALENGTH([CategoryCode]) = DATALENGTH(RTRIM([CategoryCode]))");
                    table.CheckConstraint("CK_HelpRequests_Completion", "([Status] = 6 AND [CompletedAt] IS NOT NULL) OR ([Status] <> 6 AND [CompletedAt] IS NULL)");
                    table.CheckConstraint("CK_HelpRequests_Details", "DATALENGTH([Details]) BETWEEN 20 AND 1000 AND [Details] COLLATE Latin1_General_100_BIN2 LIKE (N'%[^' + NCHAR(9) + N'-' + NCHAR(13) + N' ' + NCHAR(133) + NCHAR(160) + NCHAR(5760) + NCHAR(8192) + N'-' + NCHAR(8202) + NCHAR(8232) + NCHAR(8233) + NCHAR(8239) + NCHAR(8287) + NCHAR(12288) + N']%')");
                    table.CheckConstraint("CK_HelpRequests_Latitude", "[Latitude] BETWEEN -90 AND 90");
                    table.CheckConstraint("CK_HelpRequests_LocationSharing", "[IsLocationSharingActive] = 0 OR ([LocationSharingConsent] = 1 AND [Latitude] IS NOT NULL AND [Longitude] IS NOT NULL AND [LocationCapturedAt] IS NOT NULL AND [Status] BETWEEN 1 AND 5)");
                    table.CheckConstraint("CK_HelpRequests_LocationSnapshot", "([Latitude] IS NULL AND [Longitude] IS NULL AND [LocationCapturedAt] IS NULL) OR ([Latitude] IS NOT NULL AND [Longitude] IS NOT NULL AND [LocationCapturedAt] IS NOT NULL AND [LocationSharingConsent] = 1)");
                    table.CheckConstraint("CK_HelpRequests_Longitude", "[Longitude] BETWEEN -180 AND 180");
                    table.CheckConstraint("CK_HelpRequests_MatchingRound", "[MatchingRound] >= 0");
                    table.CheckConstraint("CK_HelpRequests_Status", "[Status] BETWEEN 1 AND 9");
                    table.CheckConstraint("CK_HelpRequests_TimestampOrder", "[UpdatedAt] >= [CreatedAt] AND ([ExpiresAt] IS NULL OR [ExpiresAt] > [CreatedAt]) AND ([LocationCapturedAt] IS NULL OR [LocationCapturedAt] <= [UpdatedAt]) AND ([CompletedAt] IS NULL OR ([CompletedAt] >= [CreatedAt] AND [CompletedAt] <= [UpdatedAt])) AND ([CancelledAt] IS NULL OR ([CancelledAt] >= [CreatedAt] AND [CancelledAt] <= [UpdatedAt]))");
                    table.CheckConstraint("CK_HelpRequests_UrgencyCode", "[UrgencyCode] COLLATE Latin1_General_100_BIN2 LIKE (N'%[^' + NCHAR(9) + N'-' + NCHAR(13) + N' ' + NCHAR(133) + NCHAR(160) + NCHAR(5760) + NCHAR(8192) + N'-' + NCHAR(8202) + NCHAR(8232) + NCHAR(8233) + NCHAR(8239) + NCHAR(8287) + NCHAR(12288) + N']%') AND DATALENGTH([UrgencyCode]) = DATALENGTH(RTRIM([UrgencyCode]))");
                    table.CheckConstraint("CK_HelpRequests_Utc", "DATEPART(TZOFFSET, [CreatedAt]) = 0 AND DATEPART(TZOFFSET, [UpdatedAt]) = 0 AND ([LocationCapturedAt] IS NULL OR DATEPART(TZOFFSET, [LocationCapturedAt]) = 0) AND ([ExpiresAt] IS NULL OR DATEPART(TZOFFSET, [ExpiresAt]) = 0) AND ([CompletedAt] IS NULL OR DATEPART(TZOFFSET, [CompletedAt]) = 0) AND ([CancelledAt] IS NULL OR DATEPART(TZOFFSET, [CancelledAt]) = 0)");
                    table.ForeignKey(
                        name: "FK_HelpRequests_Users_RequesterUserId",
                        column: x => x.RequesterUserId,
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "IdempotencyOperations",
                columns: table => new
                {
                    ActorUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OperationName = table.Column<string>(type: "varchar(100)", nullable: false, collation: "Latin1_General_100_BIN2"),
                    IdempotencyKey = table.Column<string>(type: "nvarchar(128)", nullable: false, collation: "Latin1_General_100_BIN2"),
                    RequestHash = table.Column<byte[]>(type: "varbinary(32)", maxLength: 32, nullable: false),
                    ResultResourceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ResultJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IdempotencyOperations", x => new { x.ActorUserId, x.OperationName, x.IdempotencyKey });
                    table.CheckConstraint("CK_IdempotencyOperations_ActorUserId", "[ActorUserId] <> '00000000-0000-0000-0000-000000000000'");
                    table.CheckConstraint("CK_IdempotencyOperations_CreatedAt_Utc", "DATEPART(TZOFFSET, [CreatedAt]) = 0");
                    table.CheckConstraint("CK_IdempotencyOperations_IdempotencyKey", "[IdempotencyKey] COLLATE Latin1_General_100_BIN2 LIKE (N'%[^' + NCHAR(9) + N'-' + NCHAR(13) + N' ' + NCHAR(133) + NCHAR(160) + NCHAR(5760) + NCHAR(8192) + N'-' + NCHAR(8202) + NCHAR(8232) + NCHAR(8233) + NCHAR(8239) + NCHAR(8287) + NCHAR(12288) + N']%') AND DATALENGTH([IdempotencyKey]) = DATALENGTH(RTRIM([IdempotencyKey]))");
                    table.CheckConstraint("CK_IdempotencyOperations_OperationName", "[OperationName] COLLATE Latin1_General_100_BIN2 LIKE (N'%[^' + NCHAR(9) + N'-' + NCHAR(13) + N' ' + NCHAR(133) + NCHAR(160) + NCHAR(5760) + NCHAR(8192) + N'-' + NCHAR(8202) + NCHAR(8232) + NCHAR(8233) + NCHAR(8239) + NCHAR(8287) + NCHAR(12288) + N']%') AND DATALENGTH([OperationName]) = DATALENGTH(RTRIM([OperationName]))");
                    table.CheckConstraint("CK_IdempotencyOperations_RequestHash", "DATALENGTH([RequestHash]) = 32");
                    table.CheckConstraint("CK_IdempotencyOperations_ResultJson", "ISJSON([ResultJson]) = 1");
                    table.CheckConstraint("CK_IdempotencyOperations_ResultResourceId", "[ResultResourceId] <> '00000000-0000-0000-0000-000000000000'");
                    table.ForeignKey(
                        name: "FK_IdempotencyOperations_Users_ActorUserId",
                        column: x => x.ActorUserId,
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "HelpOffers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    HelpRequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    HelperUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MatchingRound = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: false),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: false),
                    RespondedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HelpOffers", x => x.Id);
                    table.UniqueConstraint("AK_HelpOffers_Id_HelpRequestId", x => new { x.Id, x.HelpRequestId });
                    table.UniqueConstraint("AK_HelpOffers_Id_HelpRequestId_HelperUserId", x => new { x.Id, x.HelpRequestId, x.HelperUserId });
                    table.CheckConstraint("CK_HelpOffers_AcceptanceDeadline", "[Status] <> 2 OR ([RespondedAt] IS NOT NULL AND [RespondedAt] < [ExpiresAt])");
                    table.CheckConstraint("CK_HelpOffers_Expiry", "[ExpiresAt] > [CreatedAt]");
                    table.CheckConstraint("CK_HelpOffers_MatchingRound", "[MatchingRound] > 0");
                    table.CheckConstraint("CK_HelpOffers_Response", "([Status] = 1 AND [RespondedAt] IS NULL) OR ([Status] IN (2, 3) AND [RespondedAt] IS NOT NULL) OR [Status] IN (4, 5)");
                    table.CheckConstraint("CK_HelpOffers_Status", "[Status] BETWEEN 1 AND 5");
                    table.CheckConstraint("CK_HelpOffers_TimestampOrder", "[UpdatedAt] >= [CreatedAt] AND ([RespondedAt] IS NULL OR ([RespondedAt] >= [CreatedAt] AND [RespondedAt] <= [UpdatedAt]))");
                    table.CheckConstraint("CK_HelpOffers_Utc", "DATEPART(TZOFFSET, [CreatedAt]) = 0 AND DATEPART(TZOFFSET, [ExpiresAt]) = 0 AND DATEPART(TZOFFSET, [UpdatedAt]) = 0 AND ([RespondedAt] IS NULL OR DATEPART(TZOFFSET, [RespondedAt]) = 0)");
                    table.ForeignKey(
                        name: "FK_HelpOffers_HelpRequests_HelpRequestId",
                        column: x => x.HelpRequestId,
                        principalTable: "HelpRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_HelpOffers_Users_HelperUserId",
                        column: x => x.HelperUserId,
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "HelpAssignments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    HelpRequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    HelpOfferId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    HelperUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    AssignedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: false),
                    OnTheWayAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: true),
                    ArrivedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: true),
                    CompletedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: true),
                    CancelledAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HelpAssignments", x => x.Id);
                    table.UniqueConstraint("AK_HelpAssignments_HelpRequestId_HelperUserId", x => new { x.HelpRequestId, x.HelperUserId });
                    table.UniqueConstraint("AK_HelpAssignments_Id_HelpRequestId", x => new { x.Id, x.HelpRequestId });
                    table.CheckConstraint("CK_HelpAssignments_Cancellation", "([Status] = 5 AND [CancelledAt] IS NOT NULL) OR ([Status] <> 5 AND [CancelledAt] IS NULL)");
                    table.CheckConstraint("CK_HelpAssignments_Completion", "([Status] = 4 AND [CompletedAt] IS NOT NULL) OR ([Status] <> 4 AND [CompletedAt] IS NULL)");
                    table.CheckConstraint("CK_HelpAssignments_Progress", "([Status] = 1 AND [OnTheWayAt] IS NULL AND [ArrivedAt] IS NULL) OR ([Status] = 2 AND [OnTheWayAt] IS NOT NULL AND [ArrivedAt] IS NULL) OR ([Status] IN (3, 4) AND [OnTheWayAt] IS NOT NULL AND [ArrivedAt] IS NOT NULL) OR [Status] = 5");
                    table.CheckConstraint("CK_HelpAssignments_Status", "[Status] BETWEEN 1 AND 5");
                    table.CheckConstraint("CK_HelpAssignments_TimestampOrder", "[UpdatedAt] >= [AssignedAt] AND ([OnTheWayAt] IS NULL OR ([OnTheWayAt] >= [AssignedAt] AND [OnTheWayAt] <= [UpdatedAt])) AND ([ArrivedAt] IS NULL OR ([OnTheWayAt] IS NOT NULL AND [ArrivedAt] >= [OnTheWayAt] AND [ArrivedAt] <= [UpdatedAt])) AND ([CompletedAt] IS NULL OR ([ArrivedAt] IS NOT NULL AND [CompletedAt] >= [ArrivedAt] AND [CompletedAt] <= [UpdatedAt])) AND ([CancelledAt] IS NULL OR ([CancelledAt] >= [AssignedAt] AND [CancelledAt] <= [UpdatedAt] AND ([OnTheWayAt] IS NULL OR [CancelledAt] >= [OnTheWayAt]) AND ([ArrivedAt] IS NULL OR [CancelledAt] >= [ArrivedAt])))");
                    table.CheckConstraint("CK_HelpAssignments_Utc", "DATEPART(TZOFFSET, [AssignedAt]) = 0 AND DATEPART(TZOFFSET, [UpdatedAt]) = 0 AND ([OnTheWayAt] IS NULL OR DATEPART(TZOFFSET, [OnTheWayAt]) = 0) AND ([ArrivedAt] IS NULL OR DATEPART(TZOFFSET, [ArrivedAt]) = 0) AND ([CompletedAt] IS NULL OR DATEPART(TZOFFSET, [CompletedAt]) = 0) AND ([CancelledAt] IS NULL OR DATEPART(TZOFFSET, [CancelledAt]) = 0)");
                    table.ForeignKey(
                        name: "FK_HelpAssignments_HelpOffers_HelpOfferId_HelpRequestId_HelperUserId",
                        columns: x => new { x.HelpOfferId, x.HelpRequestId, x.HelperUserId },
                        principalTable: "HelpOffers",
                        principalColumns: new[] { "Id", "HelpRequestId", "HelperUserId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_HelpAssignments_HelpRequests_HelpRequestId",
                        column: x => x.HelpRequestId,
                        principalTable: "HelpRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_HelpAssignments_Users_HelperUserId",
                        column: x => x.HelperUserId,
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "HelpFeedbacks",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    HelpRequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RaterUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    HelperUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Stars = table.Column<int>(type: "int", nullable: false),
                    Comment = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HelpFeedbacks", x => x.Id);
                    table.CheckConstraint("CK_HelpFeedbacks_CreatedAt_Utc", "DATEPART(TZOFFSET, [CreatedAt]) = 0");
                    table.CheckConstraint("CK_HelpFeedbacks_DifferentUsers", "[RaterUserId] <> [HelperUserId]");
                    table.CheckConstraint("CK_HelpFeedbacks_Stars", "[Stars] BETWEEN 1 AND 5");
                    table.ForeignKey(
                        name: "FK_HelpFeedbacks_HelpAssignments_HelpRequestId_HelperUserId",
                        columns: x => new { x.HelpRequestId, x.HelperUserId },
                        principalTable: "HelpAssignments",
                        principalColumns: new[] { "HelpRequestId", "HelperUserId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_HelpFeedbacks_HelpRequests_HelpRequestId_RaterUserId",
                        columns: x => new { x.HelpRequestId, x.RaterUserId },
                        principalTable: "HelpRequests",
                        principalColumns: new[] { "Id", "RequesterUserId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_HelpFeedbacks_Users_HelperUserId",
                        column: x => x.HelperUserId,
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_HelpFeedbacks_Users_RaterUserId",
                        column: x => x.RaterUserId,
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "HelpStatusHistories",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    HelpRequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    HelpAssignmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    HelpOfferId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PreviousRequestStatus = table.Column<int>(type: "int", nullable: true),
                    NewRequestStatus = table.Column<int>(type: "int", nullable: false),
                    PreviousAssignmentStatus = table.Column<int>(type: "int", nullable: true),
                    NewAssignmentStatus = table.Column<int>(type: "int", nullable: true),
                    ActorUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ActionCode = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false, collation: "Latin1_General_100_BIN2"),
                    Reason = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    OccurredAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HelpStatusHistories", x => x.Id);
                    table.CheckConstraint("CK_HelpStatusHistories_ActionCode", "[ActionCode] COLLATE Latin1_General_100_BIN2 LIKE (N'%[^' + NCHAR(9) + N'-' + NCHAR(13) + N' ' + NCHAR(133) + NCHAR(160) + NCHAR(5760) + NCHAR(8192) + N'-' + NCHAR(8202) + NCHAR(8232) + NCHAR(8233) + NCHAR(8239) + NCHAR(8287) + NCHAR(12288) + N']%') AND DATALENGTH([ActionCode]) = DATALENGTH(RTRIM([ActionCode]))");
                    table.CheckConstraint("CK_HelpStatusHistories_AssignmentReference", "[HelpAssignmentId] IS NOT NULL OR ([PreviousAssignmentStatus] IS NULL AND [NewAssignmentStatus] IS NULL)");
                    table.CheckConstraint("CK_HelpStatusHistories_NewAssignmentStatus", "[NewAssignmentStatus] IS NULL OR [NewAssignmentStatus] BETWEEN 1 AND 5");
                    table.CheckConstraint("CK_HelpStatusHistories_NewRequestStatus", "[NewRequestStatus] BETWEEN 1 AND 9");
                    table.CheckConstraint("CK_HelpStatusHistories_OccurredAt_Utc", "DATEPART(TZOFFSET, [OccurredAt]) = 0");
                    table.CheckConstraint("CK_HelpStatusHistories_PreviousAssignmentStatus", "[PreviousAssignmentStatus] IS NULL OR [PreviousAssignmentStatus] BETWEEN 1 AND 5");
                    table.CheckConstraint("CK_HelpStatusHistories_PreviousRequestStatus", "[PreviousRequestStatus] IS NULL OR [PreviousRequestStatus] BETWEEN 1 AND 9");
                    table.ForeignKey(
                        name: "FK_HelpStatusHistories_HelpAssignments_HelpAssignmentId_HelpRequestId",
                        columns: x => new { x.HelpAssignmentId, x.HelpRequestId },
                        principalTable: "HelpAssignments",
                        principalColumns: new[] { "Id", "HelpRequestId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_HelpStatusHistories_HelpOffers_HelpOfferId_HelpRequestId",
                        columns: x => new { x.HelpOfferId, x.HelpRequestId },
                        principalTable: "HelpOffers",
                        principalColumns: new[] { "Id", "HelpRequestId" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_HelpStatusHistories_HelpRequests_HelpRequestId",
                        column: x => x.HelpRequestId,
                        principalTable: "HelpRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_HelpStatusHistories_Users_ActorUserId",
                        column: x => x.ActorUserId,
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_HelpAssignments_HelperUserId_Status",
                table: "HelpAssignments",
                columns: new[] { "HelperUserId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_HelpAssignments_HelpOfferId_HelpRequestId_HelperUserId",
                table: "HelpAssignments",
                columns: new[] { "HelpOfferId", "HelpRequestId", "HelperUserId" });

            migrationBuilder.CreateIndex(
                name: "UX_HelpAssignments_ActiveHelper",
                table: "HelpAssignments",
                column: "HelperUserId",
                unique: true,
                filter: "[Status] IN (1, 2, 3)");

            migrationBuilder.CreateIndex(
                name: "UX_HelpAssignments_HelpOfferId",
                table: "HelpAssignments",
                column: "HelpOfferId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_HelpAssignments_HelpRequestId",
                table: "HelpAssignments",
                column: "HelpRequestId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_HelperAvailabilities_IsAvailable_LastAvailabilityAt",
                table: "HelperAvailabilities",
                columns: new[] { "IsAvailable", "LastAvailabilityAt" });

            migrationBuilder.CreateIndex(
                name: "IX_HelperAvailabilities_LocationCapturedAt",
                table: "HelperAvailabilities",
                column: "LocationCapturedAt");

            migrationBuilder.CreateIndex(
                name: "IX_HelperSkills_CategoryCode_HelperUserId",
                table: "HelperSkills",
                columns: new[] { "CategoryCode", "HelperUserId" });

            migrationBuilder.CreateIndex(
                name: "IX_HelpFeedbacks_HelperUserId_CreatedAt",
                table: "HelpFeedbacks",
                columns: new[] { "HelperUserId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_HelpFeedbacks_HelpRequestId_HelperUserId",
                table: "HelpFeedbacks",
                columns: new[] { "HelpRequestId", "HelperUserId" });

            migrationBuilder.CreateIndex(
                name: "IX_HelpFeedbacks_HelpRequestId_RaterUserId",
                table: "HelpFeedbacks",
                columns: new[] { "HelpRequestId", "RaterUserId" });

            migrationBuilder.CreateIndex(
                name: "IX_HelpFeedbacks_RaterUserId_CreatedAt",
                table: "HelpFeedbacks",
                columns: new[] { "RaterUserId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "UX_HelpFeedbacks_HelpRequestId",
                table: "HelpFeedbacks",
                column: "HelpRequestId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_HelpOffers_HelperUserId_Status_ExpiresAt",
                table: "HelpOffers",
                columns: new[] { "HelperUserId", "Status", "ExpiresAt" });

            migrationBuilder.CreateIndex(
                name: "IX_HelpOffers_HelpRequestId_HelperUserId_Status",
                table: "HelpOffers",
                columns: new[] { "HelpRequestId", "HelperUserId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_HelpOffers_HelpRequestId_Status",
                table: "HelpOffers",
                columns: new[] { "HelpRequestId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_HelpOffers_Status_ExpiresAt",
                table: "HelpOffers",
                columns: new[] { "Status", "ExpiresAt" });

            migrationBuilder.CreateIndex(
                name: "UX_HelpOffers_PendingRequestHelper",
                table: "HelpOffers",
                columns: new[] { "HelpRequestId", "HelperUserId" },
                unique: true,
                filter: "[Status] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_HelpRequests_RequesterUserId_CreatedAt",
                table: "HelpRequests",
                columns: new[] { "RequesterUserId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_HelpRequests_RequesterUserId_Status",
                table: "HelpRequests",
                columns: new[] { "RequesterUserId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_HelpRequests_Status_ExpiresAt",
                table: "HelpRequests",
                columns: new[] { "Status", "ExpiresAt" });

            migrationBuilder.CreateIndex(
                name: "UX_HelpRequests_ActiveRequester",
                table: "HelpRequests",
                column: "RequesterUserId",
                unique: true,
                filter: "[Status] IN (1, 2, 3, 4, 5)");

            migrationBuilder.CreateIndex(
                name: "IX_HelpStatusHistories_ActorUserId",
                table: "HelpStatusHistories",
                column: "ActorUserId");

            migrationBuilder.CreateIndex(
                name: "IX_HelpStatusHistories_HelpAssignmentId_HelpRequestId",
                table: "HelpStatusHistories",
                columns: new[] { "HelpAssignmentId", "HelpRequestId" });

            migrationBuilder.CreateIndex(
                name: "IX_HelpStatusHistories_HelpAssignmentId_OccurredAt",
                table: "HelpStatusHistories",
                columns: new[] { "HelpAssignmentId", "OccurredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_HelpStatusHistories_HelpOfferId_HelpRequestId",
                table: "HelpStatusHistories",
                columns: new[] { "HelpOfferId", "HelpRequestId" });

            migrationBuilder.CreateIndex(
                name: "IX_HelpStatusHistories_HelpOfferId_OccurredAt",
                table: "HelpStatusHistories",
                columns: new[] { "HelpOfferId", "OccurredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_HelpStatusHistories_HelpRequestId_OccurredAt",
                table: "HelpStatusHistories",
                columns: new[] { "HelpRequestId", "OccurredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_IdempotencyOperations_CreatedAt",
                table: "IdempotencyOperations",
                column: "CreatedAt");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "HelperAvailabilities");

            migrationBuilder.DropTable(
                name: "HelperSkills");

            migrationBuilder.DropTable(
                name: "HelpFeedbacks");

            migrationBuilder.DropTable(
                name: "HelpStatusHistories");

            migrationBuilder.DropTable(
                name: "IdempotencyOperations");

            migrationBuilder.DropTable(
                name: "HelpAssignments");

            migrationBuilder.DropTable(
                name: "HelpOffers");

            migrationBuilder.DropTable(
                name: "HelpRequests");

            migrationBuilder.DropColumn(
                name: "HelpingModeEnabled",
                table: "UserPreferences");
        }
    }
}
