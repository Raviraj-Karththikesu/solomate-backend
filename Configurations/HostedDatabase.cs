using Microsoft.Data.SqlClient;

namespace Solo_Mate_backend.Configurations;

/// <summary>
/// Opt-in hosted (cloud) database for a Development-mode demo deployment, such as the
/// free Azure App Service + Azure SQL Database setup.
///
/// The module database guards normally accept only LocalDB with Windows authentication.
/// When <c>HostedDeployment:SqlServer</c> names one Azure SQL server, they also accept
/// that exact server, but only with SQL authentication over verified TLS (Encrypt on,
/// TrustServerCertificate off). The catalogue name, database identity GUID and exact
/// migration-history checks in every guard are unchanged.
///
/// Ignored outside Development (like <see cref="LocalRuntimeDatabase"/>), and unset by
/// default, so local and production behaviour are unchanged.
/// </summary>
public static class HostedDatabase
{
    public const string ServerKey = "HostedDeployment:SqlServer";
    public const string LocalDbServer = @"(localdb)\MSSQLLocalDB";
    private const string AzureSqlSuffix = ".database.windows.net";

    private static string? approvedServer;

    /// <summary>The approved hosted server host name, or null when not configured.</summary>
    public static string? ApprovedServer => approvedServer;

    public static void Configure(IConfiguration configuration, bool isDevelopment)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        approvedServer = null;
        if (!isDevelopment)
        {
            return;
        }

        var name = configuration[ServerKey];
        if (string.IsNullOrWhiteSpace(name))
        {
            return;
        }

        if (name != name.Trim() ||
            name.Length > 253 ||
            !name.EndsWith(AzureSqlSuffix, StringComparison.OrdinalIgnoreCase) ||
            name.Any(c => !(char.IsAsciiLetterOrDigit(c) || c is '.' or '-')))
        {
            throw new InvalidOperationException($"{ServerKey} must be an Azure SQL server host name.");
        }

        approvedServer = name;
    }

    /// <summary>
    /// True for <paramref name="localServer"/> with Windows authentication, or for the
    /// approved hosted server (see <see cref="IsHostedTarget"/>).
    /// </summary>
    public static bool IsApprovedTarget(SqlConnectionStringBuilder sql, string localServer = LocalDbServer)
    {
        ArgumentNullException.ThrowIfNull(sql);
        return (string.Equals(sql.DataSource, localServer, StringComparison.OrdinalIgnoreCase) &&
                sql.IntegratedSecurity) ||
               IsHostedTarget(sql);
    }

    /// <summary>
    /// True only for the configured hosted server, reached with SQL authentication over
    /// verified TLS.
    /// </summary>
    public static bool IsHostedTarget(SqlConnectionStringBuilder sql)
    {
        ArgumentNullException.ThrowIfNull(sql);
        var server = approvedServer;
        if (server is null ||
            sql.IntegratedSecurity ||
            sql.TrustServerCertificate ||
            !(sql.Encrypt == SqlConnectionEncryptOption.Mandatory ||
              sql.Encrypt == SqlConnectionEncryptOption.Strict))
        {
            return false;
        }

        var source = sql.DataSource.Trim();
        if (source.StartsWith("tcp:", StringComparison.OrdinalIgnoreCase))
        {
            source = source[4..];
        }

        if (source.EndsWith(",1433", StringComparison.Ordinal))
        {
            source = source[..^5];
        }

        return string.Equals(source, server, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Sets <c>@guid</c> to the current database's identity GUID: the recovery GUID on
    /// SQL Server, and on Azure SQL Database (engine edition 5, where
    /// <c>sys.database_recovery_status</c> does not exist) the per-database GUID name.
    /// Append a statement that reads <c>@guid</c>.
    /// </summary>
    public const string DatabaseGuidSql = """
        DECLARE @guid uniqueidentifier;
        IF CONVERT(int, SERVERPROPERTY('EngineEdition')) = 5
            SELECT @guid = TRY_CONVERT(uniqueidentifier, physical_database_name)
            FROM sys.databases
            WHERE database_id = DB_ID();
        ELSE
            EXEC sys.sp_executesql
                N'SELECT @g = database_guid FROM sys.database_recovery_status WHERE database_id = DB_ID()',
                N'@g uniqueidentifier OUTPUT',
                @g = @guid OUTPUT;
        """;
}
