using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Services.HelpMe.Application;

namespace SoloMate.HelpMe.SqlTests;

/// <summary>Controllable clock that never runs ahead of real UTC time.</summary>
internal sealed class ManualClock : TimeProvider
{
    private DateTimeOffset _now = DateTimeOffset.UtcNow.AddMinutes(-50);
    public override DateTimeOffset GetUtcNow() => _now;
    public void Advance(TimeSpan by)
    {
        _now = _now.Add(by);
        if (_now > DateTimeOffset.UtcNow) throw new InvalidOperationException("Test clock ran ahead of real time.");
    }
}

internal sealed class DevelopmentEnvironment : IHostEnvironment
{
    public string EnvironmentName { get; set; } = Environments.Development;
    public string ApplicationName { get; set; } = "SoloMate.HelpMe.SqlTests";
    public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
    public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
}

internal static class Fixture
{
    // Synthetic test codes only. Production categories/urgencies await lead decision D-HM-01.
    public static readonly Dictionary<string, string?> Settings = new()
    {
        ["Jwt:Enabled"] = "true",
        ["HelpMe:Categories:0"] = "DIRECTIONS", ["HelpMe:Categories:1"] = "TRANSPORT", ["HelpMe:Categories:2"] = "LANGUAGE",
        ["HelpMe:Urgencies:0"] = "NORMAL", ["HelpMe:Urgencies:1"] = "URGENT",
        ["Notifications:Enabled"] = "true", ["Notifications:HelpMeProducerEnabled"] = "true"
    };

    public static async Task<string> CreateDatabaseAsync()
    {
        var name = "SoloMate_HelpMe_Test_" + Guid.NewGuid().ToString("N");
        var builder = new SqlConnectionStringBuilder
        {
            DataSource = @"(localdb)\MSSQLLocalDB", InitialCatalog = "master", IntegratedSecurity = true,
            Pooling = false, TrustServerCertificate = true, ConnectRetryCount = 0
        };
        await using (var master = new SqlConnection(builder.ConnectionString))
        {
            await master.OpenAsync();
            using var command = master.CreateCommand();
            command.CommandText = "SELECT CONVERT(int, SERVERPROPERTY('IsLocalDB'))";
            if (!Equals(await command.ExecuteScalarAsync(), 1)) throw new InvalidOperationException("LocalDB required.");
            // No existence fallback: a name collision aborts the run instead of touching another database.
            command.CommandText = $"CREATE DATABASE [{name}]";
            await command.ExecuteNonQueryAsync();
        }
        builder.InitialCatalog = name;
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(builder.ConnectionString).Options);
        await db.GetService<IRelationalDatabaseCreator>().CreateTablesAsync();
        Console.WriteLine($"Created isolated database {name}");
        return builder.ConnectionString;
    }

    public static ServiceProvider BuildServices(string connection, ManualClock clock, Dictionary<string, string?>? overrides = null)
    {
        var settings = new Dictionary<string, string?>(Settings);
        foreach (var (k, v) in overrides ?? new()) settings[k] = v;
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        // Live tracking notifies the hub; these tests only need a hub that accepts and drops messages.
        services.AddSingleton<Microsoft.AspNetCore.SignalR.IHubContext<Solo_Mate_backend.Hubs.ChatHub>, SilentHubContext>();
        services.AddSingleton<TimeProvider>(clock);
        services.AddDbContext<AppDbContext>(o => o.UseSqlServer(connection));
        services.AddHelpMeModule(configuration, new DevelopmentEnvironment());
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }
}

/// <summary>Seeds synthetic accounts directly; every value is test data.</summary>
internal sealed class Seeder(IServiceProvider root, ManualClock clock)
{
    private int _counter;

    public async Task<Guid> UserAsync(string label, UserRole role = UserRole.Traveler, bool helping = false,
        string? skill = null, (double Lat, double Lon)? location = null, TimeSpan? locationAge = null,
        TimeSpan? availabilityAge = null, bool push = true, bool available = true, bool preference = true)
    {
        await using var scope = root.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = clock.GetUtcNow();
        var user = new User
        {
            FullName = "Synthetic " + label, Email = $"helpme-{label}-{++_counter}-{Guid.NewGuid():N}@example.invalid",
            Role = role, IsEmailVerified = true, IsActive = true
        };
        db.Users.Add(user);
        if (preference)
            db.UserPreferences.Add(new UserPreference
            {
                UserId = user.UserId, ThemeMode = "System", LanguageCode = "en", HelpingModeEnabled = helping,
                UpdatedAtUtc = now.AddMinutes(-30)
            });
        db.NotificationPreferences.Add(new NotificationPreference
        {
            UserId = user.UserId, PushEnabled = push, ConnectMePush = push, ChatPush = push, HelpMePush = push,
            Version = 1, UpdatedAt = now.AddMinutes(-30)
        });
        if (skill is not null)
            db.HelperSkills.Add(new HelperSkill { HelperUserId = user.UserId, CategoryCode = skill, CreatedAt = now.AddMinutes(-30) });
        if (location is { } loc)
        {
            var captured = now - (locationAge ?? TimeSpan.FromSeconds(10));
            var seen = now - (availabilityAge ?? TimeSpan.FromSeconds(10));
            db.HelperAvailabilities.Add(new HelperAvailability
            {
                HelperUserId = user.UserId, IsAvailable = available, Latitude = (decimal)loc.Lat, Longitude = (decimal)loc.Lon,
                LocationCapturedAt = captured, LocationSharingConsent = true, LastAvailabilityAt = seen,
                LastHeartbeatAt = seen, UpdatedAt = now
            });
        }
        await db.SaveChangesAsync();
        return user.UserId;
    }

    public async Task BlockAsync(Guid blocker, Guid blocked)
    {
        await using var scope = root.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Blocks.Add(new Block { BlockerId = blocker, BlockedId = blocked, CreatedAt = clock.GetUtcNow() });
        await db.SaveChangesAsync();
    }

    public async Task RestrictAsync(Guid user, Guid admin)
    {
        await using var scope = root.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.AccountRestrictions.Add(new AccountRestriction
        {
            UserId = user, AdminUserId = admin, Reason = "Synthetic restriction", CreatedAt = clock.GetUtcNow()
        });
        await db.SaveChangesAsync();
    }

    public async Task<T> QueryAsync<T>(Func<AppDbContext, Task<T>> query)
    {
        await using var scope = root.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }
}

/// <summary>A hub context that accepts every message and sends nothing (no SignalR host in these tests).</summary>
internal sealed class SilentHubContext :
    Microsoft.AspNetCore.SignalR.IHubContext<Solo_Mate_backend.Hubs.ChatHub>,
    Microsoft.AspNetCore.SignalR.IHubClients,
    Microsoft.AspNetCore.SignalR.IClientProxy,
    Microsoft.AspNetCore.SignalR.IGroupManager
{
    Microsoft.AspNetCore.SignalR.IHubClients Microsoft.AspNetCore.SignalR.IHubContext<Solo_Mate_backend.Hubs.ChatHub>.Clients => this;
    Microsoft.AspNetCore.SignalR.IGroupManager Microsoft.AspNetCore.SignalR.IHubContext<Solo_Mate_backend.Hubs.ChatHub>.Groups => this;
    public Microsoft.AspNetCore.SignalR.IClientProxy All => this;
    public Microsoft.AspNetCore.SignalR.IClientProxy AllExcept(IReadOnlyList<string> excludedConnectionIds) => this;
    public Microsoft.AspNetCore.SignalR.IClientProxy Client(string connectionId) => this;
    public Microsoft.AspNetCore.SignalR.IClientProxy Clients(IReadOnlyList<string> connectionIds) => this;
    public Microsoft.AspNetCore.SignalR.IClientProxy Group(string groupName) => this;
    public Microsoft.AspNetCore.SignalR.IClientProxy GroupExcept(string groupName, IReadOnlyList<string> excludedConnectionIds) => this;
    public Microsoft.AspNetCore.SignalR.IClientProxy Groups(IReadOnlyList<string> groupNames) => this;
    public Microsoft.AspNetCore.SignalR.IClientProxy User(string userId) => this;
    public Microsoft.AspNetCore.SignalR.IClientProxy Users(IReadOnlyList<string> userIds) => this;
    public Task SendCoreAsync(string method, object?[] args, CancellationToken cancellationToken = default) => Task.CompletedTask;
    public Task AddToGroupAsync(string connectionId, string groupName, CancellationToken cancellationToken = default) => Task.CompletedTask;
    public Task RemoveFromGroupAsync(string connectionId, string groupName, CancellationToken cancellationToken = default) => Task.CompletedTask;
}
