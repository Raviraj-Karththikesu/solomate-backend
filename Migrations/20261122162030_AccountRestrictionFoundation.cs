using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Solo_Mate_backend.Migrations
{
    /// <inheritdoc />
    public partial class AccountRestrictionFoundation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AccountRestrictions",
                columns: table => new
                {
                    RestrictionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AdminUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: false),
                    EndedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: true),
                    EndedByAdminUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    EndReason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AccountRestrictions", x => x.RestrictionId);
                    table.CheckConstraint("CK_AccountRestrictions_CreatedAt_Utc", "DATEPART(TZOFFSET, [CreatedAt]) = 0");
                    table.CheckConstraint("CK_AccountRestrictions_DistinctActor", "[UserId] <> [AdminUserId]");
                    table.CheckConstraint("CK_AccountRestrictions_DistinctEndActor", "[EndedByAdminUserId] IS NULL OR [EndedByAdminUserId] <> [UserId]");
                    table.CheckConstraint("CK_AccountRestrictions_EndedAt_Utc", "[EndedAt] IS NULL OR DATEPART(TZOFFSET, [EndedAt]) = 0");
                    table.CheckConstraint("CK_AccountRestrictions_EndState", "([EndedAt] IS NULL AND [EndedByAdminUserId] IS NULL AND [EndReason] IS NULL) OR ([EndedAt] IS NOT NULL AND [EndedByAdminUserId] IS NOT NULL AND [EndReason] IS NOT NULL AND [EndReason] COLLATE Latin1_General_100_BIN2 LIKE (N'%[^' + NCHAR(9) + N'-' + NCHAR(13) + N' ' + NCHAR(133) + NCHAR(160) + NCHAR(5760) + NCHAR(8192) + N'-' + NCHAR(8202) + NCHAR(8232) + NCHAR(8233) + NCHAR(8239) + NCHAR(8287) + NCHAR(12288) + N']%'))");
                    table.CheckConstraint("CK_AccountRestrictions_EndTime", "[EndedAt] IS NULL OR [EndedAt] >= [CreatedAt]");
                    table.CheckConstraint("CK_AccountRestrictions_Reason_Nonblank", "[Reason] COLLATE Latin1_General_100_BIN2 LIKE (N'%[^' + NCHAR(9) + N'-' + NCHAR(13) + N' ' + NCHAR(133) + NCHAR(160) + NCHAR(5760) + NCHAR(8192) + N'-' + NCHAR(8202) + NCHAR(8232) + NCHAR(8233) + NCHAR(8239) + NCHAR(8287) + NCHAR(12288) + N']%')");
                    table.ForeignKey(
                        name: "FK_AccountRestrictions_Users_AdminUserId",
                        column: x => x.AdminUserId,
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AccountRestrictions_Users_EndedByAdminUserId",
                        column: x => x.EndedByAdminUserId,
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AccountRestrictions_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AccountRestrictions_AdminUserId",
                table: "AccountRestrictions",
                column: "AdminUserId");

            migrationBuilder.CreateIndex(
                name: "IX_AccountRestrictions_EndedByAdminUserId",
                table: "AccountRestrictions",
                column: "EndedByAdminUserId");

            migrationBuilder.CreateIndex(
                name: "IX_AccountRestrictions_UserId_CreatedAt_RestrictionId",
                table: "AccountRestrictions",
                columns: new[] { "UserId", "CreatedAt", "RestrictionId" });

            migrationBuilder.CreateIndex(
                name: "UX_AccountRestrictions_ActiveUser",
                table: "AccountRestrictions",
                column: "UserId",
                unique: true,
                filter: "[EndedAt] IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AccountRestrictions");
        }
    }
}
