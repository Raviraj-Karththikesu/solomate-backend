using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.Services.Authentication;

namespace SoloMate.Jwt.SqlServerTests;

// Runs the Google sign-in scenarios (GoogleSignInSuite.cs) against the real AuthService and a real
// SQL Server LocalDB catalogue. The catalogue is created fresh from the model and dropped afterwards;
// an existing database is never touched.
internal static class Program
{
    private static async Task<int> Main()
    {
        var validatorFailures = await GoogleValidatorTests.Run();
        var name = "SoloMate_GoogleSignIn_Test_" + Guid.NewGuid().ToString("N");
        var master = Builder("master");
        var created = false;

        try
        {
            await using (var connection = new SqlConnection(master))
            {
                await connection.OpenAsync();
                await using var command = connection.CreateCommand();
                command.CommandText = "SELECT CONVERT(int, SERVERPROPERTY('IsLocalDB'))";
                if (!Equals(await command.ExecuteScalarAsync(), 1)) throw new InvalidOperationException("LocalDB required.");
                command.CommandText = $"CREATE DATABASE [{name}]";
                await command.ExecuteNonQueryAsync();
                created = true;
            }

            await using (var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlServer(Builder(name)).Options))
            {
                await db.Database.EnsureCreatedAsync();
            }

            using var host = new TestHost(new TestDatabase(Builder(name)));
            var suite = new IntegrationSuite(host);
            await suite.RunGoogleOnly();
            return suite.Failed == 0 && validatorFailures == 0 ? 0 : 1;
        }
        catch (Exception ex)
        {
            Console.WriteLine("Setup failed: " + ex.GetType().Name + ": " + ex.Message);
            return 1;
        }
        finally
        {
            if (created)
            {
                await using var connection = new SqlConnection(master);
                await connection.OpenAsync();
                await using var command = connection.CreateCommand();
                command.CommandText = $"ALTER DATABASE [{name}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{name}]";
                await command.ExecuteNonQueryAsync();
                Console.WriteLine("Dropped " + name);
            }
        }
    }

    internal static string Builder(string catalog) => new SqlConnectionStringBuilder
    {
        DataSource = @"(localdb)\MSSQLLocalDB", InitialCatalog = catalog, IntegratedSecurity = true,
        Pooling = false, ConnectRetryCount = 0, TrustServerCertificate = true, ConnectTimeout = 30
    }.ConnectionString;

    internal static string Describe(Exception ex) => ex switch
    {
        AssertionFailure => ex.Message,
        AuthServiceException auth => auth.ErrorCode.ToString(),
        _ => ex.GetType().Name + ": " + ex.Message
    };
}

internal sealed class AssertionFailure(string message) : Exception(message);

internal sealed class TestDatabase(string connectionString)
{
    internal SqlConnection Open()
    {
        var connection = new SqlConnection(connectionString);
        connection.Open();
        return connection;
    }
}

internal sealed partial class IntegrationSuite
{
    internal Task RunGoogleOnly() => GoogleRuns();
}
