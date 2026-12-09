-- Local development only. Equivalent to EF migration 20261203220000_TripPlanningGoogleReferences.
SET NOCOUNT ON;
SET XACT_ABORT ON;
IF DB_NAME() <> N'SoloMate_Local' THROW 51000, 'Wrong database. Use SoloMate_Local only.', 1;
IF CONVERT(int, SERVERPROPERTY('IsLocalDB')) <> 1 THROW 51000, 'LocalDB required.', 1;
BEGIN TRY
    BEGIN TRANSACTION;
    DECLARE @expected TABLE (MigrationId nvarchar(150) PRIMARY KEY);
    INSERT @expected VALUES (N'20261120103807_InitialSharedFoundation'),
(N'20261121043600_ProfileSettingsFoundation'),
(N'20261122044611_ConnectMeCoreFoundation'),
(N'20261122052525_ReportingAdminFoundation'),
(N'20261122060726_ServiceProviderFoundation'),
(N'20261122072649_NotificationsFoundation'),
(N'20261122143826_HelpMeFoundation'),
(N'20261122162030_AccountRestrictionFoundation'),
(N'20261202022824_HelpAssignmentsAllowReassignment'),
(N'20261202163511_MessagesAllowTripShare'),
(N'20261202170130_ProviderListingsLinkAttraction');
    IF EXISTS (SELECT MigrationId FROM @expected EXCEPT SELECT MigrationId FROM dbo.__EFMigrationsHistory)
        THROW 51000, 'Missing prerequisite migration. No changes applied.', 1;
    IF EXISTS (SELECT MigrationId FROM dbo.__EFMigrationsHistory WHERE MigrationId <> N'20261203220000_TripPlanningGoogleReferences' EXCEPT SELECT MigrationId FROM @expected)
        THROW 51000, 'Unexpected migration history. No changes applied.', 1;
    IF EXISTS (SELECT 1 FROM dbo.__EFMigrationsHistory WHERE MigrationId = N'20261203220000_TripPlanningGoogleReferences')
    BEGIN
        IF COL_LENGTH('dbo.Attractions', 'GooglePlaceId') IS NULL THROW 51000, 'Migration recorded but schema missing.', 1;
        COMMIT;
        PRINT 'Google References migration already applied.';
        RETURN;
    END;
    IF COL_LENGTH('dbo.Attractions', 'GooglePlaceId') IS NOT NULL THROW 51000, 'Untracked schema change. Review before proceeding.', 1;
    ALTER TABLE dbo.Attractions ADD GooglePlaceId varchar(512) COLLATE Latin1_General_100_BIN2 NULL;
    ALTER TABLE dbo.Attractions DROP CONSTRAINT CK_Attractions_Latitude_Range, CK_Attractions_Longitude_Range;
    ALTER TABLE dbo.Attractions ALTER COLUMN Latitude decimal(9,6) NULL;
    ALTER TABLE dbo.Attractions ALTER COLUMN Longitude decimal(9,6) NULL;
    ALTER TABLE dbo.Attractions WITH CHECK ADD CONSTRAINT CK_Attractions_Latitude_Range CHECK ([Latitude] >= -90 AND [Latitude] <= 90);
    ALTER TABLE dbo.Attractions WITH CHECK ADD CONSTRAINT CK_Attractions_Longitude_Range CHECK ([Longitude] >= -180 AND [Longitude] <= 180);
    -- Dynamic SQL avoids same-batch name resolution against the old schema.
    EXEC(N'ALTER TABLE dbo.Attractions WITH CHECK ADD CONSTRAINT CK_Attractions_ReferenceCoordinates CHECK (([GooglePlaceId] IS NULL AND [Latitude] IS NOT NULL AND [Longitude] IS NOT NULL) OR ([GooglePlaceId] IS NOT NULL AND [Latitude] IS NULL AND [Longitude] IS NULL))');
    EXEC(N'CREATE UNIQUE INDEX IX_Attractions_DistrictId_GooglePlaceId ON dbo.Attractions(DistrictId,GooglePlaceId) WHERE GooglePlaceId IS NOT NULL');
    INSERT dbo.__EFMigrationsHistory(MigrationId, ProductVersion) VALUES (N'20261203220000_TripPlanningGoogleReferences', N'8.0.22');
    COMMIT;
    PRINT 'Google References migration applied successfully.';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK;
    THROW;
END CATCH;
