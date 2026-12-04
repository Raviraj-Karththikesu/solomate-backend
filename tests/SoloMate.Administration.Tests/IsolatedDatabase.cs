using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Solo_Mate_backend.Data;

namespace SoloMate.Administration.Tests;

internal static class IsolatedDatabase
{
    public static async Task<string> CreateAsync()
    {
        var name = "SoloMate_Admin_Test_" + Guid.NewGuid().ToString("N");
        var builder = new SqlConnectionStringBuilder
        {
            DataSource = @"(localdb)\MSSQLLocalDB", InitialCatalog = "master", IntegratedSecurity = true,
            Pooling = false, TrustServerCertificate = true, ConnectRetryCount = 0
        };
        await using var master = new SqlConnection(builder.ConnectionString);
        await master.OpenAsync();
        using var command = master.CreateCommand();
        command.CommandText = "SELECT CONVERT(int, SERVERPROPERTY('IsLocalDB'))";
        if (!Equals(await command.ExecuteScalarAsync(), 1)) throw new InvalidOperationException("LocalDB required.");
        // CREATE without an existence fallback. A name collision aborts the entire run.
        command.CommandText = $"CREATE DATABASE [{name}]";
        await command.ExecuteNonQueryAsync();
        Console.WriteLine($"Created isolated database {name}");
        builder.InitialCatalog = name;
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(builder.ConnectionString).Options);
        await db.GetService<IRelationalDatabaseCreator>().CreateTablesAsync();
        await using var test = new SqlConnection(builder.ConnectionString);
        await test.OpenAsync();
        using var inventory = test.CreateCommand();
        inventory.CommandText = """
            SELECT (SELECT COUNT(*) FROM sys.tables WHERE is_ms_shipped=0),
                   (SELECT COUNT(*) FROM sys.foreign_keys),
                   (SELECT COUNT(*) FROM sys.check_constraints),
                   (SELECT COUNT(*) FROM sys.indexes AS i JOIN sys.tables AS t ON t.object_id=i.object_id
                    WHERE t.is_ms_shipped=0 AND i.index_id>0 AND i.is_primary_key=0 AND i.is_unique_constraint=0)
            """;
        using var counts = await inventory.ExecuteReaderAsync();
        await counts.ReadAsync();
        var schema = (counts.GetInt32(0), counts.GetInt32(1), counts.GetInt32(2), counts.GetInt32(3));
        Program.Check(schema == (56, 97, 226, 136), $"model-created SQL schema inventory {schema}");
        Program.Check(db.Database.GetMigrations().Count() == 12, "twelve migrations in the application assembly");
        return builder.ConnectionString;
    }
}
