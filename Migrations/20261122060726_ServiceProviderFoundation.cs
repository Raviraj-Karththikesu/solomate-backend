using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Solo_Mate_backend.Migrations
{
    /// <inheritdoc />
    public partial class ServiceProviderFoundation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ProviderProfiles",
                columns: table => new
                {
                    ProviderId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OwnerUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BusinessName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    Status = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false, defaultValue: "Draft", collation: "Latin1_General_100_BIN2"),
                    SubmittedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProviderProfiles", x => x.ProviderId);
                    table.CheckConstraint("CK_ProviderProfiles_BusinessName_Nonblank", "[BusinessName] COLLATE Latin1_General_100_BIN2 LIKE (N'%[^' + NCHAR(9) + N'-' + NCHAR(13) + N' ' + NCHAR(133) + NCHAR(160) + NCHAR(5760) + NCHAR(8192) + N'-' + NCHAR(8202) + NCHAR(8232) + NCHAR(8233) + NCHAR(8239) + NCHAR(8287) + NCHAR(12288) + N']%')");
                    table.CheckConstraint("CK_ProviderProfiles_Status", "[Status] IN ('Draft', 'PendingReview', 'Approved', 'ChangesRequested', 'Rejected', 'Suspended') AND DATALENGTH([Status]) = LEN([Status])");
                    table.CheckConstraint("CK_ProviderProfiles_SubmittedAt_Utc", "DATEPART(TZOFFSET, [SubmittedAt]) = 0");
                    table.CheckConstraint("CK_ProviderProfiles_TimestampOrder", "[SubmittedAt] IS NULL OR [UpdatedAt] >= [SubmittedAt]");
                    table.CheckConstraint("CK_ProviderProfiles_UpdatedAt_Utc", "DATEPART(TZOFFSET, [UpdatedAt]) = 0");
                    table.ForeignKey(
                        name: "FK_ProviderProfiles_Users_OwnerUserId",
                        column: x => x.OwnerUserId,
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ServiceCategories",
                columns: table => new
                {
                    CategoryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Slug = table.Column<string>(type: "varchar(100)", unicode: false, maxLength: 100, nullable: false, collation: "Latin1_General_100_BIN2"),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    SafetyRuleCode = table.Column<string>(type: "varchar(50)", unicode: false, maxLength: 50, nullable: true, collation: "Latin1_General_100_BIN2"),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ServiceCategories", x => x.CategoryId);
                    table.CheckConstraint("CK_ServiceCategories_CreatedAt_Utc", "DATEPART(TZOFFSET, [CreatedAt]) = 0");
                    table.CheckConstraint("CK_ServiceCategories_Name_Nonblank", "[Name] COLLATE Latin1_General_100_BIN2 LIKE (N'%[^' + NCHAR(9) + N'-' + NCHAR(13) + N' ' + NCHAR(133) + NCHAR(160) + NCHAR(5760) + NCHAR(8192) + N'-' + NCHAR(8202) + NCHAR(8232) + NCHAR(8233) + NCHAR(8239) + NCHAR(8287) + NCHAR(12288) + N']%')");
                    table.CheckConstraint("CK_ServiceCategories_Slug_Format", "DATALENGTH([Slug]) > 0 AND DATALENGTH([Slug]) = LEN([Slug]) AND [Slug] NOT LIKE '%[^a-z0-9-]%' AND [Slug] NOT LIKE '-%' AND [Slug] NOT LIKE '%-' AND [Slug] NOT LIKE '%--%'");
                    table.CheckConstraint("CK_ServiceCategories_TimestampOrder", "[UpdatedAt] >= [CreatedAt]");
                    table.CheckConstraint("CK_ServiceCategories_UpdatedAt_Utc", "DATEPART(TZOFFSET, [UpdatedAt]) = 0");
                });

            migrationBuilder.CreateTable(
                name: "ProviderDocuments",
                columns: table => new
                {
                    DocumentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProviderId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DocumentType = table.Column<string>(type: "varchar(50)", unicode: false, maxLength: 50, nullable: false, collation: "Latin1_General_100_BIN2"),
                    StorageKey = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProviderDocuments", x => x.DocumentId);
                    table.CheckConstraint("CK_ProviderDocuments_DocumentType_Nonblank", "[DocumentType] COLLATE Latin1_General_100_BIN2 LIKE (N'%[^' + NCHAR(9) + N'-' + NCHAR(13) + N' ' + NCHAR(133) + NCHAR(160) + NCHAR(5760) + NCHAR(8192) + N'-' + NCHAR(8202) + NCHAR(8232) + NCHAR(8233) + NCHAR(8239) + NCHAR(8287) + NCHAR(12288) + N']%')");
                    table.CheckConstraint("CK_ProviderDocuments_ExpiresAt_Utc", "DATEPART(TZOFFSET, [ExpiresAt]) = 0");
                    table.CheckConstraint("CK_ProviderDocuments_StorageKey_Nonblank", "[StorageKey] COLLATE Latin1_General_100_BIN2 LIKE (N'%[^' + NCHAR(9) + N'-' + NCHAR(13) + N' ' + NCHAR(133) + NCHAR(160) + NCHAR(5760) + NCHAR(8192) + N'-' + NCHAR(8202) + NCHAR(8232) + NCHAR(8233) + NCHAR(8239) + NCHAR(8287) + NCHAR(12288) + N']%')");
                    table.ForeignKey(
                        name: "FK_ProviderDocuments_ProviderProfiles_ProviderId",
                        column: x => x.ProviderId,
                        principalTable: "ProviderProfiles",
                        principalColumn: "ProviderId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProviderReviewDecisions",
                columns: table => new
                {
                    DecisionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProviderId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AdminUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Decision = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false, collation: "Latin1_General_100_BIN2"),
                    Reason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    InternalNotes = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    ExpectedVersion = table.Column<byte[]>(type: "binary(8)", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProviderReviewDecisions", x => x.DecisionId);
                    table.CheckConstraint("CK_ProviderReviewDecisions_CreatedAt_Utc", "DATEPART(TZOFFSET, [CreatedAt]) = 0");
                    table.CheckConstraint("CK_ProviderReviewDecisions_Decision", "[Decision] IN ('Approved', 'ChangesRequested', 'Rejected') AND DATALENGTH([Decision]) = LEN([Decision])");
                    table.CheckConstraint("CK_ProviderReviewDecisions_Reason_Nonblank", "[Reason] COLLATE Latin1_General_100_BIN2 LIKE (N'%[^' + NCHAR(9) + N'-' + NCHAR(13) + N' ' + NCHAR(133) + NCHAR(160) + NCHAR(5760) + NCHAR(8192) + N'-' + NCHAR(8202) + NCHAR(8232) + NCHAR(8233) + NCHAR(8239) + NCHAR(8287) + NCHAR(12288) + N']%')");
                    table.ForeignKey(
                        name: "FK_ProviderReviewDecisions_ProviderProfiles_ProviderId",
                        column: x => x.ProviderId,
                        principalTable: "ProviderProfiles",
                        principalColumn: "ProviderId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProviderReviewDecisions_Users_AdminUserId",
                        column: x => x.AdminUserId,
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProviderListings",
                columns: table => new
                {
                    ListingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProviderId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CategoryId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ListingType = table.Column<string>(type: "varchar(50)", unicode: false, maxLength: 50, nullable: false, collation: "Latin1_General_100_BIN2"),
                    Title = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    LocationLabel = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    PriceMin = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    PriceMax = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    CurrencyCode = table.Column<string>(type: "varchar(3)", unicode: false, maxLength: 3, nullable: true, collation: "Latin1_General_100_BIN2"),
                    Status = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false, defaultValue: "Draft", collation: "Latin1_General_100_BIN2"),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProviderListings", x => x.ListingId);
                    table.CheckConstraint("CK_ProviderListings_CurrencyCode_Format", "[CurrencyCode] IS NULL OR (DATALENGTH([CurrencyCode]) = 3 AND [CurrencyCode] LIKE '[A-Z][A-Z][A-Z]')");
                    table.CheckConstraint("CK_ProviderListings_ListingType_Nonblank", "[ListingType] COLLATE Latin1_General_100_BIN2 LIKE (N'%[^' + NCHAR(9) + N'-' + NCHAR(13) + N' ' + NCHAR(133) + NCHAR(160) + NCHAR(5760) + NCHAR(8192) + N'-' + NCHAR(8202) + NCHAR(8232) + NCHAR(8233) + NCHAR(8239) + NCHAR(8287) + NCHAR(12288) + N']%')");
                    table.CheckConstraint("CK_ProviderListings_PriceMax", "[PriceMax] IS NULL OR [PriceMax] >= 0");
                    table.CheckConstraint("CK_ProviderListings_PriceMin", "[PriceMin] IS NULL OR [PriceMin] >= 0");
                    table.CheckConstraint("CK_ProviderListings_PriceRange", "[PriceMin] IS NULL OR [PriceMax] IS NULL OR [PriceMin] <= [PriceMax]");
                    table.CheckConstraint("CK_ProviderListings_Status", "[Status] IN ('Draft', 'PendingReview', 'Published', 'ChangesRequested', 'Rejected', 'Unpublished', 'Archived') AND DATALENGTH([Status]) = LEN([Status])");
                    table.CheckConstraint("CK_ProviderListings_Title_Nonblank", "[Title] COLLATE Latin1_General_100_BIN2 LIKE (N'%[^' + NCHAR(9) + N'-' + NCHAR(13) + N' ' + NCHAR(133) + NCHAR(160) + NCHAR(5760) + NCHAR(8192) + N'-' + NCHAR(8202) + NCHAR(8232) + NCHAR(8233) + NCHAR(8239) + NCHAR(8287) + NCHAR(12288) + N']%')");
                    table.CheckConstraint("CK_ProviderListings_UpdatedAt_Utc", "DATEPART(TZOFFSET, [UpdatedAt]) = 0");
                    table.ForeignKey(
                        name: "FK_ProviderListings_ProviderProfiles_ProviderId",
                        column: x => x.ProviderId,
                        principalTable: "ProviderProfiles",
                        principalColumn: "ProviderId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProviderListings_ServiceCategories_CategoryId",
                        column: x => x.CategoryId,
                        principalTable: "ServiceCategories",
                        principalColumn: "CategoryId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ListingMedia",
                columns: table => new
                {
                    MediaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ListingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StorageKey = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    MediaType = table.Column<string>(type: "varchar(50)", unicode: false, maxLength: 50, nullable: false, collation: "Latin1_General_100_BIN2"),
                    SortOrder = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ListingMedia", x => x.MediaId);
                    table.CheckConstraint("CK_ListingMedia_MediaType_Nonblank", "[MediaType] COLLATE Latin1_General_100_BIN2 LIKE (N'%[^' + NCHAR(9) + N'-' + NCHAR(13) + N' ' + NCHAR(133) + NCHAR(160) + NCHAR(5760) + NCHAR(8192) + N'-' + NCHAR(8202) + NCHAR(8232) + NCHAR(8233) + NCHAR(8239) + NCHAR(8287) + NCHAR(12288) + N']%')");
                    table.CheckConstraint("CK_ListingMedia_SortOrder", "[SortOrder] >= 0");
                    table.CheckConstraint("CK_ListingMedia_StorageKey_Nonblank", "[StorageKey] COLLATE Latin1_General_100_BIN2 LIKE (N'%[^' + NCHAR(9) + N'-' + NCHAR(13) + N' ' + NCHAR(133) + NCHAR(160) + NCHAR(5760) + NCHAR(8192) + N'-' + NCHAR(8202) + NCHAR(8232) + NCHAR(8233) + NCHAR(8239) + NCHAR(8287) + NCHAR(12288) + N']%')");
                    table.ForeignKey(
                        name: "FK_ListingMedia_ProviderListings_ListingId",
                        column: x => x.ListingId,
                        principalTable: "ProviderListings",
                        principalColumn: "ListingId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ListingReviewDecisions",
                columns: table => new
                {
                    DecisionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ListingId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AdminUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Decision = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false, collation: "Latin1_General_100_BIN2"),
                    Reason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    InternalNotes = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    ExpectedVersion = table.Column<byte[]>(type: "binary(8)", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset(7)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ListingReviewDecisions", x => x.DecisionId);
                    table.CheckConstraint("CK_ListingReviewDecisions_CreatedAt_Utc", "DATEPART(TZOFFSET, [CreatedAt]) = 0");
                    table.CheckConstraint("CK_ListingReviewDecisions_Decision", "[Decision] IN ('Approved', 'ChangesRequested', 'Rejected') AND DATALENGTH([Decision]) = LEN([Decision])");
                    table.CheckConstraint("CK_ListingReviewDecisions_Reason_Nonblank", "[Reason] COLLATE Latin1_General_100_BIN2 LIKE (N'%[^' + NCHAR(9) + N'-' + NCHAR(13) + N' ' + NCHAR(133) + NCHAR(160) + NCHAR(5760) + NCHAR(8192) + N'-' + NCHAR(8202) + NCHAR(8232) + NCHAR(8233) + NCHAR(8239) + NCHAR(8287) + NCHAR(12288) + N']%')");
                    table.ForeignKey(
                        name: "FK_ListingReviewDecisions_ProviderListings_ListingId",
                        column: x => x.ListingId,
                        principalTable: "ProviderListings",
                        principalColumn: "ListingId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ListingReviewDecisions_Users_AdminUserId",
                        column: x => x.AdminUserId,
                        principalTable: "Users",
                        principalColumn: "UserId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ListingMedia_ListingId_SortOrder",
                table: "ListingMedia",
                columns: new[] { "ListingId", "SortOrder" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ListingReviewDecisions_AdminUserId_CreatedAt",
                table: "ListingReviewDecisions",
                columns: new[] { "AdminUserId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ListingReviewDecisions_ListingId_CreatedAt_DecisionId",
                table: "ListingReviewDecisions",
                columns: new[] { "ListingId", "CreatedAt", "DecisionId" });

            migrationBuilder.CreateIndex(
                name: "IX_ListingReviewDecisions_ListingId_ExpectedVersion",
                table: "ListingReviewDecisions",
                columns: new[] { "ListingId", "ExpectedVersion" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProviderDocuments_ProviderId_DocumentType",
                table: "ProviderDocuments",
                columns: new[] { "ProviderId", "DocumentType" });

            migrationBuilder.CreateIndex(
                name: "IX_ProviderListings_CategoryId_Status",
                table: "ProviderListings",
                columns: new[] { "CategoryId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_ProviderListings_ProviderId_Status",
                table: "ProviderListings",
                columns: new[] { "ProviderId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_ProviderListings_ProviderId_UpdatedAt_ListingId",
                table: "ProviderListings",
                columns: new[] { "ProviderId", "UpdatedAt", "ListingId" });

            migrationBuilder.CreateIndex(
                name: "IX_ProviderListings_Status_UpdatedAt_ListingId",
                table: "ProviderListings",
                columns: new[] { "Status", "UpdatedAt", "ListingId" });

            migrationBuilder.CreateIndex(
                name: "IX_ProviderProfiles_OwnerUserId",
                table: "ProviderProfiles",
                column: "OwnerUserId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProviderProfiles_Status_UpdatedAt_ProviderId",
                table: "ProviderProfiles",
                columns: new[] { "Status", "UpdatedAt", "ProviderId" });

            migrationBuilder.CreateIndex(
                name: "IX_ProviderReviewDecisions_AdminUserId_CreatedAt",
                table: "ProviderReviewDecisions",
                columns: new[] { "AdminUserId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ProviderReviewDecisions_ProviderId_CreatedAt_DecisionId",
                table: "ProviderReviewDecisions",
                columns: new[] { "ProviderId", "CreatedAt", "DecisionId" });

            migrationBuilder.CreateIndex(
                name: "IX_ProviderReviewDecisions_ProviderId_ExpectedVersion",
                table: "ProviderReviewDecisions",
                columns: new[] { "ProviderId", "ExpectedVersion" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ServiceCategories_IsActive_Name_CategoryId",
                table: "ServiceCategories",
                columns: new[] { "IsActive", "Name", "CategoryId" });

            migrationBuilder.CreateIndex(
                name: "IX_ServiceCategories_Slug",
                table: "ServiceCategories",
                column: "Slug",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ListingMedia");

            migrationBuilder.DropTable(
                name: "ListingReviewDecisions");

            migrationBuilder.DropTable(
                name: "ProviderDocuments");

            migrationBuilder.DropTable(
                name: "ProviderReviewDecisions");

            migrationBuilder.DropTable(
                name: "ProviderListings");

            migrationBuilder.DropTable(
                name: "ProviderProfiles");

            migrationBuilder.DropTable(
                name: "ServiceCategories");
        }
    }
}
