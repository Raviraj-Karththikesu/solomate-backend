using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Solo_Mate_backend.Migrations
{
    /// <inheritdoc />
    public partial class ProviderListingsLinkAttraction : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "AttractionId",
                table: "ProviderListings",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProviderListings_AttractionId_Status",
                table: "ProviderListings",
                columns: new[] { "AttractionId", "Status" });

            migrationBuilder.AddForeignKey(
                name: "FK_ProviderListings_Attractions_AttractionId",
                table: "ProviderListings",
                column: "AttractionId",
                principalTable: "Attractions",
                principalColumn: "AttractionId",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ProviderListings_Attractions_AttractionId",
                table: "ProviderListings");

            migrationBuilder.DropIndex(
                name: "IX_ProviderListings_AttractionId_Status",
                table: "ProviderListings");

            migrationBuilder.DropColumn(
                name: "AttractionId",
                table: "ProviderListings");
        }
    }
}
