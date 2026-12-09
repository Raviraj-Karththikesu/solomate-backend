using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;

namespace Solo_Mate_backend.Services.Administration;

public sealed class AdministrationDatabaseGuard
{
    private static readonly string[] Release08 =
    [
        "20261120103807_InitialSharedFoundation", "20261121043600_ProfileSettingsFoundation",
        "20261122044611_ConnectMeCoreFoundation", "20261122052525_ReportingAdminFoundation",
        "20261122060726_ServiceProviderFoundation", "20261122072649_NotificationsFoundation",
        "20261122143826_HelpMeFoundation", "20261122162030_AccountRestrictionFoundation",
        "20261202022824_HelpAssignmentsAllowReassignment",
        "20261202163511_MessagesAllowTripShare",
        "20261202170130_ProviderListingsLinkAttraction",
        "20261203220000_TripPlanningGoogleReferences",
        "20261204031852_PlacePhotosAndListingMapPoint",
        "20261209161502_ProviderBusinessDetails"
    ];

    private readonly string dataSource;
    private readonly string serverName;
    private readonly string databaseName;
    private readonly Guid databaseGuid;

    public AdministrationDatabaseGuard(IConfiguration configuration)
    {
        var section = configuration.GetSection("Administration:ApprovedDatabase");
        dataSource = Required(section, "DataSource");
        serverName = Required(section, "ServerName");
        databaseName = Required(section, "DatabaseName");
        if (!Guid.TryParseExact(section["DatabaseGuid"], "D", out databaseGuid) || databaseGuid == Guid.Empty ||
            new[] { "master", "model", "msdb", "tempdb", "SoloMateDb" }.Contains(databaseName, StringComparer.OrdinalIgnoreCase))
            throw Rejected();
    }

    private static string Required(IConfiguration section, string name)
    {
        var value = section[name];
        if (string.IsNullOrWhiteSpace(value) || value != value.Trim() || value.Any(char.IsControl))
            throw Rejected();
        return value;
    }

    private static InvalidOperationException Rejected() =>
        new("Administration requires the approved isolated SQL Server database and exact approved migration history.");

    public void ValidateConnection(string connectionString)
    {
        SqlConnectionStringBuilder sql;
        try { sql = new SqlConnectionStringBuilder(connectionString); }
        catch (ArgumentException) { throw Rejected(); }
        if (!string.Equals(sql.DataSource, dataSource, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(sql.InitialCatalog, databaseName, StringComparison.Ordinal) ||
            sql.AttachDBFilename.Length != 0 || sql.FailoverPartner.Length != 0 || sql.UserInstance)
            throw Rejected();
    }

    public void ValidateIdentity(string actualServer, string actualDatabase, Guid actualGuid)
    {
        if (!string.Equals(actualServer, serverName, StringComparison.OrdinalIgnoreCase) ||
            actualDatabase != databaseName || actualGuid != databaseGuid)
            throw Rejected();
    }

    public static void ValidateMigrations(IEnumerable<string> migrations)
    {
        if (!Release08.SequenceEqual(migrations, StringComparer.Ordinal)) throw Rejected();
    }

    public async Task VerifyAsync(AppDbContext db, CancellationToken ct)
    {
        if (db.Database.GetDbConnection() is not SqlConnection connection) throw Rejected();
        ValidateConnection(connection.ConnectionString);
        try
        {
            await db.Database.OpenConnectionAsync(ct);
            try
            {
                using var command = connection.CreateCommand();
                command.CommandText = """
                    SELECT CONVERT(nvarchar(128), SERVERPROPERTY('ServerName')), DB_NAME(), database_guid
                    FROM sys.database_recovery_status WHERE database_id = DB_ID() AND database_id > 4
                    """;
                await using (var reader = await command.ExecuteReaderAsync(ct))
                {
                    if (!await reader.ReadAsync(ct) || reader.IsDBNull(0) || reader.IsDBNull(1) || reader.IsDBNull(2))
                        throw Rejected();
                    ValidateIdentity(reader.GetString(0), reader.GetString(1), reader.GetGuid(2));
                }
                command.CommandText = "SELECT MigrationId FROM dbo.__EFMigrationsHistory ORDER BY MigrationId";
                var migrations = new List<string>();
                await using var history = await command.ExecuteReaderAsync(ct);
                while (await history.ReadAsync(ct)) migrations.Add(history.GetString(0));
                ValidateMigrations(migrations);
            }
            finally { await db.Database.CloseConnectionAsync(); }
        }
        catch (SqlException) { throw Rejected(); }
    }
}
