using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Solo_Mate_backend.Migrations
{
    /// <inheritdoc />
    public partial class ReportingAdminFoundation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AdminAuditEvents",
                columns: table => new
                {
                    AuditId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ActorUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Action = table.Column<string>(type: "varchar(80)", unicode: false, maxLength: 80, nullable: false, collation: "Latin1_General_100_BIN2"),
                    TargetType = table.Column<string>(type: "varchar(40)", unicode: false, maxLength: 40, nullable: false, collation: "Latin1_General_100_BIN2"),
                    TargetId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: false),
                    CorrelationId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AdminAuditEvents", x => x.AuditId);
                    table.CheckConstraint("CK_AdminAuditEvents_Action_Nonblank", "[Action] COLLATE Latin1_General_100_BIN2 LIKE (N'%[^' + NCHAR(9) + N'-' + NCHAR(13) + N' ' + NCHAR(133) + NCHAR(160) + NCHAR(5760) + NCHAR(8192) + N'-' + NCHAR(8202) + NCHAR(8232) + NCHAR(8233) + NCHAR(8239) + NCHAR(8287) + NCHAR(12288) + N']%')");
                    table.CheckConstraint("CK_AdminAuditEvents_CreatedAt_Utc", "DATEPART(TZOFFSET, [CreatedAt]) = 0");
                    table.CheckConstraint("CK_AdminAuditEvents_TargetType_Nonblank", "[TargetType] COLLATE Latin1_General_100_BIN2 LIKE (N'%[^' + NCHAR(9) + N'-' + NCHAR(13) + N' ' + NCHAR(133) + NCHAR(160) + NCHAR(5760) + NCHAR(8192) + N'-' + NCHAR(8202) + NCHAR(8232) + NCHAR(8233) + NCHAR(8239) + NCHAR(8287) + NCHAR(12288) + N']%')");
                    table.ForeignKey(
                        name: "FK_AdminAuditEvents_Users_ActorUserId",
                        column: x => x.ActorUserId,
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Reports",
                columns: table => new
                {
                    ReportId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReporterId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReportedUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    MessageId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Origin = table.Column<string>(type: "varchar(32)", unicode: false, maxLength: 32, nullable: false, collation: "Latin1_General_100_BIN2"),
                    Category = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false, collation: "Latin1_General_100_BIN2"),
                    Details = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Status = table.Column<string>(type: "varchar(16)", unicode: false, maxLength: 16, nullable: false, defaultValue: "Open", collation: "Latin1_General_100_BIN2"),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Reports", x => x.ReportId);
                    table.CheckConstraint("CK_Reports_Category_Nonblank", "[Category] COLLATE Latin1_General_100_BIN2 LIKE (N'%[^' + NCHAR(9) + N'-' + NCHAR(13) + N' ' + NCHAR(133) + NCHAR(160) + NCHAR(5760) + NCHAR(8192) + N'-' + NCHAR(8202) + NCHAR(8232) + NCHAR(8233) + NCHAR(8239) + NCHAR(8287) + NCHAR(12288) + N']%')");
                    table.CheckConstraint("CK_Reports_CreatedAt_Utc", "DATEPART(TZOFFSET, [CreatedAt]) = 0");
                    table.CheckConstraint("CK_Reports_DifferentUsers", "[ReporterId] <> [ReportedUserId]");
                    table.CheckConstraint("CK_Reports_Origin_Nonblank", "[Origin] COLLATE Latin1_General_100_BIN2 LIKE (N'%[^' + NCHAR(9) + N'-' + NCHAR(13) + N' ' + NCHAR(133) + NCHAR(160) + NCHAR(5760) + NCHAR(8192) + N'-' + NCHAR(8202) + NCHAR(8232) + NCHAR(8233) + NCHAR(8239) + NCHAR(8287) + NCHAR(12288) + N']%')");
                    table.CheckConstraint("CK_Reports_Status", "[Status] IN ('Open', 'Reviewing', 'Resolved', 'Dismissed') AND DATALENGTH([Status]) = LEN([Status])");
                    table.CheckConstraint("CK_Reports_UpdatedAtUtc_Utc", "DATEPART(TZOFFSET, [UpdatedAtUtc]) = 0");
                    table.CheckConstraint("CK_Reports_UpdateTime", "[UpdatedAtUtc] >= [CreatedAt]");
                    table.ForeignKey(
                        name: "FK_Reports_Messages_MessageId",
                        column: x => x.MessageId,
                        principalTable: "Messages",
                        principalColumn: "MessageId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Reports_Users_ReportedUserId",
                        column: x => x.ReportedUserId,
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Reports_Users_ReporterId",
                        column: x => x.ReporterId,
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ReportDecisions",
                columns: table => new
                {
                    DecisionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReportId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AdminUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Decision = table.Column<string>(type: "varchar(16)", unicode: false, maxLength: 16, nullable: false, collation: "Latin1_General_100_BIN2"),
                    Reason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReportDecisions", x => x.DecisionId);
                    table.CheckConstraint("CK_ReportDecisions_CreatedAt_Utc", "DATEPART(TZOFFSET, [CreatedAt]) = 0");
                    table.CheckConstraint("CK_ReportDecisions_Decision", "[Decision] IN ('Resolved', 'Dismissed') AND DATALENGTH([Decision]) = LEN([Decision])");
                    table.CheckConstraint("CK_ReportDecisions_Reason_Nonblank", "[Reason] COLLATE Latin1_General_100_BIN2 LIKE (N'%[^' + NCHAR(9) + N'-' + NCHAR(13) + N' ' + NCHAR(133) + NCHAR(160) + NCHAR(5760) + NCHAR(8192) + N'-' + NCHAR(8202) + NCHAR(8232) + NCHAR(8233) + NCHAR(8239) + NCHAR(8287) + NCHAR(12288) + N']%')");
                    table.ForeignKey(
                        name: "FK_ReportDecisions_Reports_ReportId",
                        column: x => x.ReportId,
                        principalTable: "Reports",
                        principalColumn: "ReportId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReportDecisions_Users_AdminUserId",
                        column: x => x.AdminUserId,
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AdminAuditEvents_Action_CreatedAt_AuditId",
                table: "AdminAuditEvents",
                columns: new[] { "Action", "CreatedAt", "AuditId" });

            migrationBuilder.CreateIndex(
                name: "IX_AdminAuditEvents_ActorUserId_CreatedAt_AuditId",
                table: "AdminAuditEvents",
                columns: new[] { "ActorUserId", "CreatedAt", "AuditId" });

            migrationBuilder.CreateIndex(
                name: "IX_AdminAuditEvents_CreatedAt_AuditId",
                table: "AdminAuditEvents",
                columns: new[] { "CreatedAt", "AuditId" });

            migrationBuilder.CreateIndex(
                name: "IX_AdminAuditEvents_TargetType_TargetId_CreatedAt_AuditId",
                table: "AdminAuditEvents",
                columns: new[] { "TargetType", "TargetId", "CreatedAt", "AuditId" });

            migrationBuilder.CreateIndex(
                name: "IX_ReportDecisions_AdminUserId_CreatedAt",
                table: "ReportDecisions",
                columns: new[] { "AdminUserId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ReportDecisions_ReportId",
                table: "ReportDecisions",
                column: "ReportId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Reports_CreatedAt_ReportId",
                table: "Reports",
                columns: new[] { "CreatedAt", "ReportId" });

            migrationBuilder.CreateIndex(
                name: "IX_Reports_MessageId",
                table: "Reports",
                column: "MessageId");

            migrationBuilder.CreateIndex(
                name: "IX_Reports_Origin_Category_CreatedAt_ReportId",
                table: "Reports",
                columns: new[] { "Origin", "Category", "CreatedAt", "ReportId" });

            migrationBuilder.CreateIndex(
                name: "IX_Reports_ReportedUserId_CreatedAt_ReportId",
                table: "Reports",
                columns: new[] { "ReportedUserId", "CreatedAt", "ReportId" });

            migrationBuilder.CreateIndex(
                name: "IX_Reports_ReporterId_CreatedAt_ReportId",
                table: "Reports",
                columns: new[] { "ReporterId", "CreatedAt", "ReportId" });

            migrationBuilder.CreateIndex(
                name: "IX_Reports_Status_CreatedAt_ReportId",
                table: "Reports",
                columns: new[] { "Status", "CreatedAt", "ReportId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AdminAuditEvents");

            migrationBuilder.DropTable(
                name: "ReportDecisions");

            migrationBuilder.DropTable(
                name: "Reports");
        }
    }
}
