using Microsoft.EntityFrameworkCore.Migrations;
#nullable disable
namespace Solo_Mate_backend.Migrations;
public partial class TripPlanningGoogleReferences : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(name: "GooglePlaceId", table: "Attractions", type: "varchar(512)", unicode: false, maxLength: 512, nullable: true, collation: "Latin1_General_100_BIN2");
        migrationBuilder.DropCheckConstraint(name: "CK_Attractions_Latitude_Range", table: "Attractions");
        migrationBuilder.DropCheckConstraint(name: "CK_Attractions_Longitude_Range", table: "Attractions");
        migrationBuilder.AlterColumn<decimal>(name: "Latitude", table: "Attractions", type: "decimal(9,6)", precision: 9, scale: 6, nullable: true, oldClrType: typeof(decimal), oldType: "decimal(9,6)", oldPrecision: 9, oldScale: 6);
        migrationBuilder.AlterColumn<decimal>(name: "Longitude", table: "Attractions", type: "decimal(9,6)", precision: 9, scale: 6, nullable: true, oldClrType: typeof(decimal), oldType: "decimal(9,6)", oldPrecision: 9, oldScale: 6);
        migrationBuilder.AddCheckConstraint(name: "CK_Attractions_Latitude_Range", table: "Attractions", sql: "[Latitude] >= -90 AND [Latitude] <= 90");
        migrationBuilder.AddCheckConstraint(name: "CK_Attractions_Longitude_Range", table: "Attractions", sql: "[Longitude] >= -180 AND [Longitude] <= 180");
        migrationBuilder.AddCheckConstraint(name: "CK_Attractions_ReferenceCoordinates", table: "Attractions", sql: "([GooglePlaceId] IS NULL AND [Latitude] IS NOT NULL AND [Longitude] IS NOT NULL) OR ([GooglePlaceId] IS NOT NULL AND [Latitude] IS NULL AND [Longitude] IS NULL)");
        migrationBuilder.CreateIndex(name: "IX_Attractions_DistrictId_GooglePlaceId", table: "Attractions", columns: new[] { "DistrictId", "GooglePlaceId" }, unique: true, filter: "[GooglePlaceId] IS NOT NULL");
    }
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("IF EXISTS (SELECT 1 FROM dbo.Attractions WHERE GooglePlaceId IS NOT NULL) THROW 51000, 'Cannot roll back: saved Google references exist. Restore a verified pre-migration backup instead.', 1;");
        migrationBuilder.DropIndex(name: "IX_Attractions_DistrictId_GooglePlaceId", table: "Attractions");
        migrationBuilder.DropCheckConstraint(name: "CK_Attractions_ReferenceCoordinates", table: "Attractions");
        migrationBuilder.DropColumn(name: "GooglePlaceId", table: "Attractions");
        migrationBuilder.DropCheckConstraint(name: "CK_Attractions_Latitude_Range", table: "Attractions");
        migrationBuilder.DropCheckConstraint(name: "CK_Attractions_Longitude_Range", table: "Attractions");
        migrationBuilder.AlterColumn<decimal>(name: "Latitude", table: "Attractions", type: "decimal(9,6)", precision: 9, scale: 6, nullable: false, oldClrType: typeof(decimal), oldType: "decimal(9,6)", oldPrecision: 9, oldScale: 6, oldNullable: true);
        migrationBuilder.AlterColumn<decimal>(name: "Longitude", table: "Attractions", type: "decimal(9,6)", precision: 9, scale: 6, nullable: false, oldClrType: typeof(decimal), oldType: "decimal(9,6)", oldPrecision: 9, oldScale: 6, oldNullable: true);
        migrationBuilder.AddCheckConstraint(name: "CK_Attractions_Latitude_Range", table: "Attractions", sql: "[Latitude] >= -90 AND [Latitude] <= 90");
        migrationBuilder.AddCheckConstraint(name: "CK_Attractions_Longitude_Range", table: "Attractions", sql: "[Longitude] >= -180 AND [Longitude] <= 180");
    }
}
