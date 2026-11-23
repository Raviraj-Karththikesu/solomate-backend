using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.Services.Administration;

namespace SoloMate.Administration.Tests;

// This opt-in test runner is tied to the single catalogue restored and verified in J27.
internal static class Release08Target
{
    private const string Source = @"(localdb)\MSSQLLocalDB";
    private const string Catalog = "SoloMate_J26_Administration_Release08";
    internal static readonly string ConnectionString = new SqlConnectionStringBuilder
    {
        DataSource = Source, InitialCatalog = Catalog, IntegratedSecurity = true,
        Pooling = false, TrustServerCertificate = true, ConnectRetryCount = 0
    }.ConnectionString;

    private static readonly AdministrationDatabaseGuard Guard = new(new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Administration:ApprovedDatabase:DataSource"] = Source,
            ["Administration:ApprovedDatabase:ServerName"] = Environment.GetEnvironmentVariable("SOLOMATE_ADMIN_APPROVED_SERVER") ?? throw new InvalidOperationException("Verified LocalDB server identity must be supplied."),
            ["Administration:ApprovedDatabase:DatabaseName"] = Catalog,
            ["Administration:ApprovedDatabase:DatabaseGuid"] = "f6aec01e-12d3-470e-8d49-4d2b3d38b333"
        }).Build());

    internal static async Task OpenAsync(AppDbContext db)
    {
        Guard.ValidateConnection(db.Database.GetDbConnection().ConnectionString);
        // Retain this exact connection for the entire request, including the mutation.
        await db.Database.OpenConnectionAsync();
        await Guard.VerifyAsync(db, default);
    }

    internal static async Task LockRunAsync(AppDbContext db)
    {
        using var command = db.Database.GetDbConnection().CreateCommand();
        command.CommandText = """
            DECLARE @result int;
            EXEC @result = sys.sp_getapplock @Resource=N'SoloMate.Administration.Release08.Tests',
                @LockMode='Exclusive', @LockOwner='Session', @LockTimeout=0;
            SELECT @result;
            """;
        if ((int)(await command.ExecuteScalarAsync())! < 0)
            throw new InvalidOperationException("Another Administration SQL test owns this catalogue.");
    }

    internal static async Task VerifyBaselineAsync(AppDbContext db)
    {
        await Guard.VerifyAsync(db, default);
        using var command = db.Database.GetDbConnection().CreateCommand();
        command.CommandText = """
            IF (SELECT COUNT(*) FROM sys.tables WHERE is_ms_shipped=0) <> 56
                OR (SELECT COUNT(*) FROM sys.foreign_keys) <> 95
                OR (SELECT COUNT(*) FROM sys.check_constraints) <> 222
                OR (SELECT COUNT(*) FROM sys.indexes i JOIN sys.tables t ON t.object_id=i.object_id
                    WHERE t.is_ms_shipped=0 AND i.index_id>0 AND i.is_primary_key=0 AND i.is_unique_constraint=0) <> 134
                OR EXISTS(SELECT 1 FROM sys.foreign_keys WHERE is_disabled=1 OR is_not_trusted=1)
                OR EXISTS(SELECT 1 FROM sys.check_constraints WHERE is_disabled=1 OR is_not_trusted=1)
                THROW 51000,'Unexpected Release 08 schema.',1;
            DECLARE @query nvarchar(max)=(SELECT STRING_AGG(CONVERT(nvarchar(max),
                N'SELECT COUNT_BIG(*) n FROM '+QUOTENAME(SCHEMA_NAME(schema_id))+N'.'+QUOTENAME(name)),N' UNION ALL ')
                FROM sys.tables WHERE is_ms_shipped=0 AND object_id<>OBJECT_ID(N'dbo.__EFMigrationsHistory'));
            SET @query=N'SELECT SUM(n) FROM ('+@query+N') counts';
            EXEC sys.sp_executesql @query;
            """;
        if (!Equals(await command.ExecuteScalarAsync(), 0L))
            throw new InvalidOperationException("Application rows differ from the verified empty J27 baseline.");
    }
}
