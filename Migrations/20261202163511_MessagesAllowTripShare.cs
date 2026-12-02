using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Solo_Mate_backend.Migrations
{
    /// <inheritdoc />
    public partial class MessagesAllowTripShare : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Messages_Content",
                table: "Messages");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Messages_Kind",
                table: "Messages");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Messages_Content",
                table: "Messages",
                sql: "([DeletedForEveryoneAt] IS NOT NULL AND [Text] IS NULL AND [PayloadJson] IS NULL) OR ([DeletedForEveryoneAt] IS NULL AND (([Kind] = 'Text' AND [Text] IS NOT NULL AND [Text] COLLATE Latin1_General_100_BIN2 LIKE (N'%[^' + NCHAR(9) + N'-' + NCHAR(13) + N' ' + NCHAR(133) + NCHAR(160) + NCHAR(5760) + NCHAR(8192) + N'-' + NCHAR(8202) + NCHAR(8232) + NCHAR(8233) + NCHAR(8239) + NCHAR(8287) + NCHAR(12288) + N']%') AND [PayloadJson] IS NULL) OR ([Kind] IN ('Image', 'Pdf') AND [PayloadJson] IS NULL) OR ([Kind] IN ('Location', 'Contact', 'TripShare') AND [PayloadJson] IS NOT NULL)))");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Messages_Kind",
                table: "Messages",
                sql: "[Kind] IN ('Text', 'Image', 'Pdf', 'Location', 'Contact', 'TripShare') AND DATALENGTH([Kind]) = LEN([Kind])");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Messages_Content",
                table: "Messages");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Messages_Kind",
                table: "Messages");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Messages_Content",
                table: "Messages",
                sql: "([DeletedForEveryoneAt] IS NOT NULL AND [Text] IS NULL AND [PayloadJson] IS NULL) OR ([DeletedForEveryoneAt] IS NULL AND (([Kind] = 'Text' AND [Text] IS NOT NULL AND [Text] COLLATE Latin1_General_100_BIN2 LIKE (N'%[^' + NCHAR(9) + N'-' + NCHAR(13) + N' ' + NCHAR(133) + NCHAR(160) + NCHAR(5760) + NCHAR(8192) + N'-' + NCHAR(8202) + NCHAR(8232) + NCHAR(8233) + NCHAR(8239) + NCHAR(8287) + NCHAR(12288) + N']%') AND [PayloadJson] IS NULL) OR ([Kind] IN ('Image', 'Pdf') AND [PayloadJson] IS NULL) OR ([Kind] IN ('Location', 'Contact') AND [PayloadJson] IS NOT NULL)))");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Messages_Kind",
                table: "Messages",
                sql: "[Kind] IN ('Text', 'Image', 'Pdf', 'Location', 'Contact') AND DATALENGTH([Kind]) = LEN([Kind])");
        }
    }
}
