using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace SoloMate.BuildingBlocks.Infrastructure.Persistence;

public static class DatabaseServiceCollectionExtensions
{
    public static IServiceCollection AddDatabaseFoundation(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddOptions<DatabaseOptions>()
            .Bind(configuration.GetSection(DatabaseOptions.SectionName))
            .Validate(options => !string.IsNullOrWhiteSpace(options.ConnectionStringName),
                "Database:ConnectionStringName is required.")
            .Validate(options => options.MaxRetryCount >= 0, "Database:MaxRetryCount cannot be negative.")
            .Validate(options => options.MaxRetryDelaySeconds >= 0,
                "Database:MaxRetryDelaySeconds cannot be negative.")
            .ValidateOnStart();

        return services;
    }

    public static IServiceCollection AddModuleDbContext<TContext>(
        this IServiceCollection services,
        IConfiguration configuration,
        string moduleName)
        where TContext : DbContext
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(moduleName);

        DatabaseOptions databaseOptions = configuration
            .GetSection(DatabaseOptions.SectionName)
            .Get<DatabaseOptions>() ?? new DatabaseOptions();

        string? connectionString = configuration.GetConnectionString(databaseOptions.ConnectionStringName);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new OptionsValidationException(
                $"ConnectionStrings:{databaseOptions.ConnectionStringName}",
                typeof(string),
                ["The SQL Server connection string is not configured. Use development settings, user secrets, or an environment variable."]);
        }

        string migrationsHistoryTable = $"__EFMigrationsHistory_{NormalizeIdentifier(moduleName)}";

        services.AddDbContext<TContext>(options =>
            options.UseSqlServer(connectionString, sqlServerOptions =>
            {
                sqlServerOptions.MigrationsAssembly(typeof(TContext).Assembly.GetName().Name);
                sqlServerOptions.MigrationsHistoryTable(migrationsHistoryTable);
                sqlServerOptions.EnableRetryOnFailure(
                    databaseOptions.MaxRetryCount,
                    TimeSpan.FromSeconds(databaseOptions.MaxRetryDelaySeconds),
                    errorNumbersToAdd: null);
            }));

        services.AddHealthChecks()
            .AddDbContextCheck<TContext>(
                name: $"sqlserver-{moduleName.ToLowerInvariant()}",
                tags: ["ready", "database"]);

        return services;
    }

    private static string NormalizeIdentifier(string value) =>
        new(value.Where(char.IsLetterOrDigit).ToArray());
}
