using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;

namespace Solo_Mate_backend.Services.ConnectMe;

public static class ConnectMeRuntimeDatabaseGuard
{
    public const string ApprovedDatabase =
        "SoloMate_Prasanna_ConnectMe_Release08";

    public const string ApprovedServer =
        @"(localdb)\MSSQLLocalDB";

    private static readonly string[] ApprovedMigrations =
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
        "20261204031852_PlacePhotosAndListingMapPoint",
        "20261209161502_ProviderBusinessDetails"
    ];

    public static async Task VerifyAsync(
        AppDbContext db,
        CancellationToken cancellationToken = default,
        string? approvedDatabaseOverride = null)
    {
        ArgumentNullException.ThrowIfNull(db);

        var approvedDatabase = approvedDatabaseOverride ?? ApprovedDatabase;

        if (!db.Database.IsSqlServer())
        {
            throw new InvalidOperationException(
                "Connect Me requires the approved SQL Server database.");
        }

        var connection = db.Database.GetDbConnection();

        var settings = new SqlConnectionStringBuilder(
            connection.ConnectionString);

        if (!string.Equals(
                settings.DataSource,
                ApprovedServer,
                StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(
                settings.InitialCatalog,
                approvedDatabase,
                StringComparison.Ordinal) ||
            !settings.IntegratedSecurity ||
            !string.IsNullOrWhiteSpace(
                settings.AttachDBFilename) ||
            !string.IsNullOrWhiteSpace(
                settings.FailoverPartner))
        {
            throw new InvalidOperationException(
                "Connect Me database activation denied.");
        }

        await db.Database.OpenConnectionAsync(
            cancellationToken);

        try
        {
            await using var command =
                connection.CreateCommand();

            command.CommandText = "SELECT DB_NAME();";

            var actualDatabase =
                await command.ExecuteScalarAsync(
                    cancellationToken);

            if (actualDatabase is not string name ||
                !string.Equals(
                    name,
                    approvedDatabase,
                    StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    "Connect Me database identity mismatch.");
            }

            var applied = (
                await db.Database.GetAppliedMigrationsAsync(
                    cancellationToken))
                .OrderBy(x => x, StringComparer.Ordinal)
                .ToArray();

            var expected = ApprovedMigrations
                .OrderBy(x => x, StringComparer.Ordinal)
                .ToArray();

            if (!applied.SequenceEqual(
                    expected, StringComparer.Ordinal))
            {
                throw new InvalidOperationException(
                    "Connect Me approved migration inventory mismatch.");
            }

            if ((await db.Database.GetPendingMigrationsAsync(
                    cancellationToken)).Any())
            {
                throw new InvalidOperationException(
                    "Connect Me database has pending migrations.");
            }
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
    }
}
