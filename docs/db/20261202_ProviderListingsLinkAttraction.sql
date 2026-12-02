BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202170130_ProviderListingsLinkAttraction'
)
BEGIN
    ALTER TABLE [ProviderListings] ADD [AttractionId] uniqueidentifier NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202170130_ProviderListingsLinkAttraction'
)
BEGIN
    CREATE INDEX [IX_ProviderListings_AttractionId_Status] ON [ProviderListings] ([AttractionId], [Status]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202170130_ProviderListingsLinkAttraction'
)
BEGIN
    ALTER TABLE [ProviderListings] ADD CONSTRAINT [FK_ProviderListings_Attractions_AttractionId] FOREIGN KEY ([AttractionId]) REFERENCES [Attractions] ([AttractionId]) ON DELETE NO ACTION;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202170130_ProviderListingsLinkAttraction'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261202170130_ProviderListingsLinkAttraction', N'8.0.22');
END;
GO

COMMIT;
GO

