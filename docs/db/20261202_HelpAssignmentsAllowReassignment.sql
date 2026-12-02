BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202022824_HelpAssignmentsAllowReassignment'
)
BEGIN
    DROP INDEX [UX_HelpAssignments_HelpRequestId] ON [HelpAssignments];
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202022824_HelpAssignmentsAllowReassignment'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_HelpAssignments_HelpRequestId] ON [HelpAssignments] ([HelpRequestId]) WHERE [Status] IN (1, 2, 3, 4)');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202022824_HelpAssignmentsAllowReassignment'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261202022824_HelpAssignmentsAllowReassignment', N'8.0.22');
END;
GO

COMMIT;
GO

