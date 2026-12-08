using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SoloMate.PackChecker.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTravelerPackLists : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TravelerPackLists",
                columns: table => new
                {
                    TravelerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Revision = table.Column<long>(type: "bigint", nullable: false),
                    TripJson = table.Column<string>(type: "nvarchar(max)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TravelerPackLists", x => x.TravelerId);
                    table.CheckConstraint("CK_TravelerPackLists_TripJson", "ISJSON([TripJson]) = 1");
                    table.ForeignKey(
                        name: "FK_TravelerPackLists_Users_TravelerId",
                        column: x => x.TravelerId,
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Cascade);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TravelerPackLists");
        }
    }
}
