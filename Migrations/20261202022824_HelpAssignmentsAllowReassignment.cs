using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Solo_Mate_backend.Migrations
{
    /// <inheritdoc />
    public partial class HelpAssignmentsAllowReassignment : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_HelpAssignments_HelpRequestId",
                table: "HelpAssignments");

            migrationBuilder.CreateIndex(
                name: "UX_HelpAssignments_HelpRequestId",
                table: "HelpAssignments",
                column: "HelpRequestId",
                unique: true,
                filter: "[Status] IN (1, 2, 3, 4)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_HelpAssignments_HelpRequestId",
                table: "HelpAssignments");

            migrationBuilder.CreateIndex(
                name: "UX_HelpAssignments_HelpRequestId",
                table: "HelpAssignments",
                column: "HelpRequestId",
                unique: true);
        }
    }
}
