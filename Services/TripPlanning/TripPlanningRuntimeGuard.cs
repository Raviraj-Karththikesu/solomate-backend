using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Solo_Mate_backend.Data;

namespace Solo_Mate_backend.Services.TripPlanning;

public static class TripPlanningRuntimeGuard
{
    // Exact migration chain approved in SQL Release 08.
    private static readonly string[] ExpectedMigrations =
    [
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
        "20261204031852_PlacePhotosAndListingMapPoint"
    ];

    private static readonly string[] ForbiddenDatabases =
        ["SoloMateDb", "master", "model", "msdb", "tempdb"];

    public static void ValidateConfiguration(
        IHostEnvironment environment, IConfiguration configuration, bool jwtEnabled)
    {
        if (!environment.IsDevelopment() || !jwtEnabled)
            throw new InvalidOperationException("Trip Planning requires Development and centralized JWT.");

        // Unresolved lifecycle dependencies are enforced
        // at the repository operation boundary.
        _ = GetApprovedDatabaseGuid(configuration);
        ValidateConnection(configuration, configuration.GetConnectionString("SoloMate"));
    }

    private static Guid GetApprovedDatabaseGuid(IConfiguration configuration)
    {
        if (!Guid.TryParse(configuration["TripPlanning:ApprovedDatabaseGuid"], out var id) ||
            id == Guid.Empty)
        {
            throw new InvalidOperationException(
                "A lead-approved isolated database GUID is required.");
        }

        return id;
    }

    private static SqlConnectionStringBuilder ValidateConnection(
        IConfiguration configuration, string? connectionString)
    {
        string? approvedName = configuration["TripPlanning:ApprovedDatabaseName"];
        string? approvedServer = configuration["TripPlanning:ApprovedDatabaseServer"];

        // The approved server is LocalDB, or the opt-in hosted server (see HostedDatabase).
        bool hosted = Solo_Mate_backend.Configurations.HostedDatabase.ApprovedServer is { } hostedServer &&
            string.Equals(approvedServer, hostedServer, StringComparison.OrdinalIgnoreCase);

        if (string.IsNullOrWhiteSpace(approvedName) ||
            ForbiddenDatabases.Contains(approvedName, StringComparer.OrdinalIgnoreCase) ||
            !(hosted || string.Equals(approvedServer, @"(localdb)\MSSQLLocalDB", StringComparison.OrdinalIgnoreCase)) ||
            string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException("An approved isolated LocalDB target is required.");

        SqlConnectionStringBuilder sql;
        try { sql = new SqlConnectionStringBuilder(connectionString); }
        catch (ArgumentException)
        {
            throw new InvalidOperationException("Invalid Trip Planning database configuration.");
        }

        bool targetApproved = hosted
            ? Solo_Mate_backend.Configurations.HostedDatabase.IsHostedTarget(sql)
            : string.Equals(sql.DataSource, approvedServer, StringComparison.OrdinalIgnoreCase) && sql.IntegratedSecurity;

        if (!targetApproved ||
            !string.Equals(sql.InitialCatalog, approvedName, StringComparison.Ordinal) ||
            !string.IsNullOrEmpty(sql.AttachDBFilename) ||
            !string.IsNullOrEmpty(sql.FailoverPartner) || sql.UserInstance)
            throw new InvalidOperationException("Trip Planning database target is not the approved isolated LocalDB.");

        return sql;
    }

    public static async Task VerifyDatabaseAsync(IServiceProvider services,
        IConfiguration configuration, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var connection = context.Database.GetDbConnection();
        var expected = ValidateConnection(configuration, connection.ConnectionString);
        var approvedDatabaseGuid = GetApprovedDatabaseGuid(configuration);

        if (!context.Database.GetMigrations().OrderBy(x => x, StringComparer.Ordinal)
                .SequenceEqual(ExpectedMigrations, StringComparer.Ordinal))
            throw new InvalidOperationException("Source migration chain differs from the approved Google References release.");

        // Open only after checking the configured server and catalog.
        await context.Database.OpenConnectionAsync(cancellationToken);
        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT DB_NAME();";
            var actual = await command.ExecuteScalarAsync(cancellationToken) as string;
            if (!string.Equals(actual, expected.InitialCatalog, StringComparison.Ordinal))
                throw new InvalidOperationException("Connected database identity does not match the approved target.");

            // A database name alone is not an identity: a database can be
            // dropped and recreated under the same name. Fail closed if the
            // recovery identity is missing, inaccessible or different.
            await using var identityCommand = connection.CreateCommand();
            identityCommand.CommandText =
                Solo_Mate_backend.Configurations.HostedDatabase.DatabaseGuidSql + "\nSELECT @guid;";

            var identity = await identityCommand.ExecuteScalarAsync(cancellationToken);
            if (identity is not Guid actualDatabaseGuid ||
                actualDatabaseGuid == Guid.Empty ||
                actualDatabaseGuid != approvedDatabaseGuid)
            {
                throw new InvalidOperationException(
                    "Connected database GUID does not match the lead-approved isolated database.");
            }

            var applied = await context.Database.GetAppliedMigrationsAsync(cancellationToken);
            if (!applied.OrderBy(x => x, StringComparer.Ordinal)
                    .SequenceEqual(ExpectedMigrations, StringComparer.Ordinal))
                throw new InvalidOperationException("Database migration history differs from the approved Google References release.");
        }
        finally
        {
            await context.Database.CloseConnectionAsync();
        }
    }
}
