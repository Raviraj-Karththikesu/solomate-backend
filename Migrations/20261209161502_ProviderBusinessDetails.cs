using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Solo_Mate_backend.Migrations
{
    /// <inheritdoc />
    public partial class ProviderBusinessDetails : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "CategoryId",
                table: "ProviderProfiles",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ContactEmail",
                table: "ProviderProfiles",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ContactPhone",
                table: "ProviderProfiles",
                type: "varchar(30)",
                unicode: false,
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LocationLabel",
                table: "ProviderProfiles",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProviderProfiles_CategoryId",
                table: "ProviderProfiles",
                column: "CategoryId");

            migrationBuilder.AddForeignKey(
                name: "FK_ProviderProfiles_ServiceCategories_CategoryId",
                table: "ProviderProfiles",
                column: "CategoryId",
                principalTable: "ServiceCategories",
                principalColumn: "CategoryId",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ProviderProfiles_ServiceCategories_CategoryId",
                table: "ProviderProfiles");

            migrationBuilder.DropIndex(
                name: "IX_ProviderProfiles_CategoryId",
                table: "ProviderProfiles");

            migrationBuilder.DropColumn(
                name: "CategoryId",
                table: "ProviderProfiles");

            migrationBuilder.DropColumn(
                name: "ContactEmail",
                table: "ProviderProfiles");

            migrationBuilder.DropColumn(
                name: "ContactPhone",
                table: "ProviderProfiles");

            migrationBuilder.DropColumn(
                name: "LocationLabel",
                table: "ProviderProfiles");
        }
    }
}
