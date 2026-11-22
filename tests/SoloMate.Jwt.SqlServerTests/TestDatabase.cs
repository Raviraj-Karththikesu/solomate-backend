using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;

namespace SoloMate.Jwt.SqlServerTests;

internal sealed class TestDatabase(string server, int databaseId)
{
    internal const string Name = "SoloMate_Raviraj_JwtIntegration_HelpMe_20261122";
    private static readonly string[] Approved =
    [
        "20261120103807_InitialSharedFoundation", "20261121043600_ProfileSettingsFoundation",
        "20261122044611_ConnectMeCoreFoundation", "20261122052525_ReportingAdminFoundation",
        "20261122060726_ServiceProviderFoundation", "20261122072649_NotificationsFoundation",
        "20261122143826_HelpMeFoundation"
    ];

    internal static bool HasApprovedMigrationInventory(
        IEnumerable<string> migrations) =>
        migrations.SequenceEqual(Approved);

    private static SqlConnection Connect(string catalog)
    {
        var settings = new SqlConnectionStringBuilder
        {
            DataSource = @"(localdb)\MSSQLLocalDB", InitialCatalog = catalog, IntegratedSecurity = true,
            Pooling = false, ConnectRetryCount = 0, TrustServerCertificate = true, ConnectTimeout = 15
        };
        var connection = new SqlConnection(settings.ConnectionString);
        try { connection.Open(); return connection; }
        catch { connection.Dispose(); throw; }
    }

    private static (string Server, int Id) Identity(SqlConnection connection, string catalog)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT CONVERT(int, SERVERPROPERTY('IsLocalDB')), CONVERT(nvarchar(128), SERVERPROPERTY('ServerName')),
                   DB_NAME(), CONVERT(int, DB_ID()), CONVERT(nvarchar(64), SERVERPROPERTY('ProductVersion'))
            """;
        using var reader = command.ExecuteReader();
        if (!reader.Read() || reader.GetInt32(0) != 1 || reader.GetString(2) != catalog)
            throw new InvalidOperationException("Unexpected SQL endpoint or catalog.");
        if (catalog == "master")
            Console.WriteLine($"Preflight: {reader.GetString(1)}, SQL Server {reader.GetString(4)}, master.");
        return (reader.GetString(1), reader.GetInt32(3));
    }

    internal SqlConnection Open()
    {
        var connection = Connect(Name);
        try
        {
            if (Identity(connection, Name) != (server, databaseId))
                throw new InvalidOperationException("Target identity changed.");
            return connection;
        }
        catch { connection.Dispose(); throw; }
    }

    internal static async Task<TestDatabase?> Provision()
    {
        using var master = Connect("master");
        var identity = Identity(master, "master");
        using var command = master.CreateCommand();
        command.CommandText = $"SELECT CONVERT(int, DB_ID(N'{Name}'))";
        if (command.ExecuteScalar() is int existing)
        {
            using var prior = new TestDatabase(identity.Server, existing).Open();
            Console.WriteLine($"STOP: existing database {identity.Server}/{Name}, ID {existing}.");
            using var history = prior.CreateCommand();
            history.CommandText = """
                IF OBJECT_ID(N'dbo.__EFMigrationsHistory', N'U') IS NOT NULL
                    SELECT MigrationId, ProductVersion FROM dbo.__EFMigrationsHistory ORDER BY MigrationId;
                """;
            using var rows = history.ExecuteReader();
            if (!rows.HasRows) Console.WriteLine("No applied migration history.");
            while (rows.Read()) Console.WriteLine($"History: {rows.GetString(0)} ({rows.GetString(1)})");
            return null;
        }

        // An intervening CREATE causes this statement to fail; never adopt or drop an existing database.
        command.CommandText = $"CREATE DATABASE [{Name}]";
        command.ExecuteNonQuery();
        command.CommandText = $"SELECT CONVERT(int, DB_ID(N'{Name}'))";
        var id = (int)command.ExecuteScalar()!;
        var target = new TestDatabase(identity.Server, id);
        using var connection = target.Open();
        Console.WriteLine($"Created and verified {identity.Server}/{Name}, ID {id}.");
        using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(connection).Options);
        if (!db.Database.GetMigrations().SequenceEqual(Approved))
            throw new InvalidOperationException("Compiled migrations differ from the approved inventory.");
        await db.Database.MigrateAsync();
        var applied = (await db.Database.GetAppliedMigrationsAsync()).ToArray();
        if (!applied.SequenceEqual(Approved)) throw new InvalidOperationException("Unexpected migration history.");
        foreach (var migration in applied) Console.WriteLine("Applied " + migration);
        return target;
    }
}
