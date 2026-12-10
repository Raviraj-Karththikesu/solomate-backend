using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Solo_Mate_backend.Data;

namespace Solo_Mate_backend.Services.ServiceProviders;

/// <summary>
/// Limits provider runtime activation to the approved
/// isolated Release 08 development database.
/// Never creates, migrates or repairs a database.
/// </summary>
public sealed class ProviderDatabaseGuard
{
    public const string ApprovedDatabaseName =
        "SoloMate_Vimaltan_ServiceProvider_Release08";

    private static readonly string[] Release08 =
    {
        "20261120103807_InitialSharedFoundation",
        "20261121043600_ProfileSettingsFoundation",
        "20261122044611_ConnectMeCoreFoundation",
        "20261122052525_ReportingAdminFoundation",
        "20261122060726_ServiceProviderFoundation",
        "20261122072649_NotificationsFoundation",
        "20261122143826_HelpMeFoundation",
        "20261122162030_AccountRestrictionFoundation",
        "20261202022824_HelpAssignmentsAllowReassignment",
        "20261202163511_MessagesAllowTripShare",
        "20261202170130_ProviderListingsLinkAttraction",
        "20261203220000_TripPlanningGoogleReferences",
        "20261204031852_PlacePhotosAndListingMapPoint",
        "20261209161502_ProviderBusinessDetails"
    };

    private readonly string _approvedDatabaseName;
    private readonly string _dataSource;
    private readonly string _serverName;
    private readonly Guid _databaseGuid;

    public ProviderDatabaseGuard(
        IConfiguration configuration,
        string? approvedDatabaseOverride = null)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        _approvedDatabaseName = approvedDatabaseOverride ?? ApprovedDatabaseName;

        var section = configuration.GetSection(
            "ServiceProviders:ApprovedDatabase");

        _dataSource = Required(section, "DataSource");
        _serverName = Required(section, "ServerName");

        if (!Guid.TryParseExact(
                section["DatabaseGuid"],
                "D",
                out _databaseGuid) ||
            _databaseGuid == Guid.Empty)
        {
            throw Rejected();
        }
    }

    public static void RequireActivation(
        bool isDevelopment,
        bool jwtEnabled)
    {
        if (!isDevelopment || !jwtEnabled)
        {
            throw new InvalidOperationException(
                "Service Providers require Development and centralized JWT.");
        }
    }

    private static string Required(
        IConfiguration configuration,
        string name)
    {
        var value = configuration[name];

        if (string.IsNullOrWhiteSpace(value) ||
            value != value.Trim() ||
            value.Any(char.IsControl))
        {
            throw Rejected();
        }

        return value;
    }

    private static InvalidOperationException Rejected()
    {
        return new InvalidOperationException(
            "Service Providers require the approved isolated database and exact approved migration history.");
    }

    public void ValidateConnection(string connectionString)
    {
        SqlConnectionStringBuilder sql;

        try
        {
            sql = new SqlConnectionStringBuilder(
                connectionString);
        }
        catch (ArgumentException)
        {
            throw Rejected();
        }

        if (!string.Equals(
                sql.DataSource,
                _dataSource,
                StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(
                sql.InitialCatalog,
                _approvedDatabaseName,
                StringComparison.Ordinal) ||
            sql.AttachDBFilename.Length != 0 ||
            sql.FailoverPartner.Length != 0 ||
            sql.UserInstance)
        {
            throw Rejected();
        }
    }

    public void ValidateIdentity(
        string serverName,
        string databaseName,
        Guid databaseGuid)
    {
        if (!string.Equals(
                serverName,
                _serverName,
                StringComparison.OrdinalIgnoreCase) ||
            databaseName != _approvedDatabaseName ||
            databaseGuid != _databaseGuid)
        {
            throw Rejected();
        }
    }

    public static void ValidateMigrations(
        IEnumerable<string> migrations)
    {
        if (!Release08.SequenceEqual(
                migrations,
                StringComparer.Ordinal))
        {
            throw Rejected();
        }
    }

    public async Task VerifyAsync(
        AppDbContext context,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        if (context.Database.GetDbConnection()
            is not SqlConnection connection)
        {
            throw Rejected();
        }

        ValidateConnection(connection.ConnectionString);

        try
        {
            await context.Database.OpenConnectionAsync(
                cancellationToken);

            try
            {
                using var command = connection.CreateCommand();

                command.CommandText = """
                    SELECT
                        CONVERT(nvarchar(128), SERVERPROPERTY('ServerName')),
                        DB_NAME(),
                        database_guid
                    FROM sys.database_recovery_status
                    WHERE database_id = DB_ID()
                        AND database_id > 4
                    """;

                await using (var reader =
                    await command.ExecuteReaderAsync(
                        cancellationToken))
                {
                    if (!await reader.ReadAsync(
                            cancellationToken) ||
                        reader.IsDBNull(0) ||
                        reader.IsDBNull(1) ||
                        reader.IsDBNull(2))
                    {
                        throw Rejected();
                    }

                    ValidateIdentity(
                        reader.GetString(0),
                        reader.GetString(1),
                        reader.GetGuid(2));
                }

                command.CommandText = """
                    SELECT MigrationId
                    FROM dbo.__EFMigrationsHistory
                    ORDER BY MigrationId
                    """;

                var migrations = new List<string>();

                await using var history =
                    await command.ExecuteReaderAsync(
                        cancellationToken);

                while (await history.ReadAsync(
                    cancellationToken))
                {
                    migrations.Add(history.GetString(0));
                }

                ValidateMigrations(migrations);
            }
            finally
            {
                await context.Database.CloseConnectionAsync();
            }
        }
        catch (SqlException)
        {
            // Do not expose credentials or server diagnostics.
            throw Rejected();
        }
    }
}
