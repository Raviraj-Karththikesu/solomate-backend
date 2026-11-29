using System.Security.Cryptography;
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
using Solo_Mate_backend.Interfaces.Services.Notifications;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Services.HelpMe.Application;
using Solo_Mate_backend.Services.Notifications.Application;

namespace SoloMate.Notifications.SqlTests;

/// <summary>Starts 9 days in the past so 7-day boundary expiry can be tested without running ahead of real time.</summary>
internal sealed class ManualClock : TimeProvider
{
    private DateTimeOffset _now = DateTimeOffset.UtcNow.AddDays(-9);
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
    public string ApplicationName { get; set; } = "SoloMate.Notifications.SqlTests";
    public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
    public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
}

/// <summary>Scripted push transport: no network, no real tokens. Records what it was asked to send.</summary>
internal sealed class FakePushSender : IPushNotificationSender
{
    public bool Configured { get; set; } = true;
    public Queue<PushSendResult> Script { get; } = new();
    public List<(string Token, PushMessage Message)> Sent { get; } = new();
    public bool IsConfigured => Configured;
    public Task<PushSendResult> SendAsync(string deviceToken, PushMessage message, CancellationToken cancellationToken)
    {
        Sent.Add((deviceToken, message));
        return Task.FromResult(Script.Count > 0 ? Script.Dequeue() : PushSendResult.Success("fake-" + Guid.NewGuid().ToString("N")));
    }
}

internal static class Fixture
{
    public static readonly Dictionary<string, string?> Settings = new()
    {
        ["Jwt:Enabled"] = "true",
        // Synthetic HelpMe codes (producer for real events); production values await D-HM-01.
        ["HelpMe:Categories:0"] = "DIRECTIONS", ["HelpMe:Urgencies:0"] = "NORMAL",
        ["Notifications:Enabled"] = "true", ["Notifications:HelpMeProducerEnabled"] = "true"
    };

    public static async Task<string> CreateDatabaseAsync()
    {
        var name = "SoloMate_Notifications_Test_" + Guid.NewGuid().ToString("N");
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
            command.CommandText = $"CREATE DATABASE [{name}]";
            await command.ExecuteNonQueryAsync();
        }
        builder.InitialCatalog = name;
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(builder.ConnectionString).Options);
        await db.GetService<IRelationalDatabaseCreator>().CreateTablesAsync();
        Console.WriteLine($"Created isolated database {name}");
        return builder.ConnectionString;
    }

    public static ServiceProvider Build(string connection, ManualClock clock, FakePushSender? sender,
        Dictionary<string, string?>? overrides = null)
    {
        var settings = new Dictionary<string, string?>(Settings);
        foreach (var (k, v) in overrides ?? new()) settings[k] = v;
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(clock);
        services.AddDbContext<AppDbContext>(o => o.UseSqlServer(connection));
        if (sender is not null) services.AddSingleton<IPushNotificationSender>(sender);
        services.AddHelpMeModule(configuration, new DevelopmentEnvironment());
        services.AddNotificationsModule(configuration, new DevelopmentEnvironment());
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }
}

internal sealed record TestUser(Guid Id, Guid Session);

internal sealed class Seeder(IServiceProvider root, ManualClock clock)
{
    private int _n;

    public async Task<TestUser> UserAsync(string label, bool helping = false, (double Lat, double Lon)? location = null,
        bool pushPreference = true, bool preferenceRow = true, UserRole role = UserRole.Traveler)
    {
        await using var scope = root.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = clock.GetUtcNow();
        var user = new User
        {
            FullName = "Synthetic " + label, Email = $"notify-{label}-{++_n}-{Guid.NewGuid():N}@example.invalid",
            Role = role, IsEmailVerified = true, IsActive = true
        };
        var family = Guid.NewGuid();
        db.Users.Add(user);
        db.RefreshSessions.Add(new RefreshSession
        {
            UserId = user.UserId, TokenHash = RandomNumberGenerator.GetBytes(32), TokenFamilyId = family,
            ExpiresAt = DateTime.UtcNow.AddDays(30), CreatedAt = now.UtcDateTime.AddMinutes(-5)
        });
        db.UserPreferences.Add(new UserPreference
        {
            UserId = user.UserId, ThemeMode = "System", LanguageCode = "en", HelpingModeEnabled = helping, UpdatedAtUtc = now.AddMinutes(-30)
        });
        if (preferenceRow)
            db.NotificationPreferences.Add(new NotificationPreference
            {
                UserId = user.UserId, PushEnabled = pushPreference, ConnectMePush = true, ChatPush = true, HelpMePush = true,
                Version = 1, UpdatedAt = now.AddMinutes(-30)
            });
        if (location is { } loc)
        {
            db.HelperSkills.Add(new HelperSkill { HelperUserId = user.UserId, CategoryCode = "DIRECTIONS", CreatedAt = now.AddMinutes(-30) });
            db.HelperAvailabilities.Add(new HelperAvailability
            {
                HelperUserId = user.UserId, IsAvailable = true, Latitude = (decimal)loc.Lat, Longitude = (decimal)loc.Lon,
                LocationCapturedAt = now.AddSeconds(-5), LocationSharingConsent = true, LastAvailabilityAt = now.AddSeconds(-5),
                LastHeartbeatAt = now.AddSeconds(-5), UpdatedAt = now
            });
        }
        await db.SaveChangesAsync();
        return new TestUser(user.UserId, family);
    }

    public async Task<T> QueryAsync<T>(Func<AppDbContext, Task<T>> query)
    {
        await using var scope = root.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }
}
