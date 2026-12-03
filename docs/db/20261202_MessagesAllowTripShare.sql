BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202163511_MessagesAllowTripShare'
)
BEGIN
    ALTER TABLE [Messages] DROP CONSTRAINT [CK_Messages_Content];
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202163511_MessagesAllowTripShare'
)
BEGIN
    ALTER TABLE [Messages] DROP CONSTRAINT [CK_Messages_Kind];
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202163511_MessagesAllowTripShare'
)
BEGIN
    EXEC(N'ALTER TABLE [Messages] ADD CONSTRAINT [CK_Messages_Content] CHECK (([DeletedForEveryoneAt] IS NOT NULL AND [Text] IS NULL AND [PayloadJson] IS NULL) OR ([DeletedForEveryoneAt] IS NULL AND (([Kind] = ''Text'' AND [Text] IS NOT NULL AND [Text] COLLATE Latin1_General_100_BIN2 LIKE (N''%[^'' + NCHAR(9) + N''-'' + NCHAR(13) + N'' '' + NCHAR(133) + NCHAR(160) + NCHAR(5760) + NCHAR(8192) + N''-'' + NCHAR(8202) + NCHAR(8232) + NCHAR(8233) + NCHAR(8239) + NCHAR(8287) + NCHAR(12288) + N'']%'') AND [PayloadJson] IS NULL) OR ([Kind] IN (''Image'', ''Pdf'') AND [PayloadJson] IS NULL) OR ([Kind] IN (''Location'', ''Contact'', ''TripShare'') AND [PayloadJson] IS NOT NULL))))');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202163511_MessagesAllowTripShare'
)
BEGIN
    EXEC(N'ALTER TABLE [Messages] ADD CONSTRAINT [CK_Messages_Kind] CHECK ([Kind] IN (''Text'', ''Image'', ''Pdf'', ''Location'', ''Contact'', ''TripShare'') AND DATALENGTH([Kind]) = LEN([Kind]))');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202163511_MessagesAllowTripShare'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261202163511_MessagesAllowTripShare', N'8.0.22');
END;
GO

COMMIT;
GO

