
using Microsoft.Data.SqlClient;
using Solo_Mate_backend.Services.Authentication;

namespace SoloMate.Jwt.SqlServerTests;

internal static class Program
{
    private static async Task<int> Main(string[] args)
    {
        try
        {
            // Dedicated HTTP security integration tests.
            if (args is ["--http"])
            {
                return await HttpSecuritySuite.RunAsync();
            }

            // Existing SQL Server integration tests.
            var database = await TestDatabase.Provision();

            if (database == null)
                return 2;

            using var host = new TestHost(database);

            var suite = new IntegrationSuite(host);

            await suite.Run();

            return suite.Failed == 0 ? 0 : 1;
        }
        catch (Exception ex)
        {
            Console.WriteLine("Setup failed: " + Describe(ex));

            return 1;
        }
    }

    // Print assertion labels and error classifications only.
    // Never print provider inputs.
    internal static string Describe(Exception ex) => ex switch
    {
        AssertionFailure => ex.Message,

        AuthServiceException auth =>
            auth.ErrorCode.ToString(),

        _ when ex.GetBaseException() is SqlException sql =>
            $"SQL error {sql.Number}, line {sql.LineNumber}",

        _ => ex.GetType().Name + " at " + ex.TargetSite?.Name
    };
}

internal sealed class AssertionFailure(string message)
    : Exception(message);
