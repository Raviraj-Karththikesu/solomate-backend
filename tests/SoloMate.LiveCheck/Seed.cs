using System.Security.Cryptography;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Services.Authentication;

namespace SoloMate.LiveCheck;

internal sealed record DatabaseIdentity(string ServerName, string DatabaseName, Guid DatabaseGuid, int Migrations, int Tables);

/// <summary>A synthetic account. The password lives only in this process's memory.</summary>
internal sealed record Account(Guid Id, string Email, string Password, UserRole Role, string Label)
{
    public string AccessToken { get; set; } = "";
    public string RefreshToken { get; set; } = "";
}

internal static class Database
{
    public const string Server = @"(localdb)\MSSQLLocalDB";

    public static string ConnectionString(string database)
    {
        if (string.Equals(database, "SoloMateDb", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("The shared SoloMateDb catalogue must never be used by the live check.");
        return new SqlConnectionStringBuilder
        {
            DataSource = Server, InitialCatalog = database, IntegratedSecurity = true, TrustServerCertificate = true
        }.ConnectionString;
    }

    public static AppDbContext Context(string database) =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(ConnectionString(database)).Options);

    /// <summary>Reads the guard identity values at run time; never creates or migrates anything.</summary>
    public static async Task<DatabaseIdentity> ReadIdentityAsync(string database)
    {
        await using var connection = new SqlConnection(ConnectionString(database));
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT CONVERT(nvarchar(128), SERVERPROPERTY('ServerName')), DB_NAME(), database_guid,
                   (SELECT COUNT(*) FROM dbo.__EFMigrationsHistory),
                   (SELECT COUNT(*) FROM sys.tables WHERE is_ms_shipped = 0)
            FROM sys.database_recovery_status WHERE database_id = DB_ID() AND database_id > 4
            """;
        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync()) throw new InvalidOperationException("Database identity unavailable for " + database);
        return new DatabaseIdentity(reader.GetString(0), reader.GetString(1), reader.GetGuid(2), reader.GetInt32(3), reader.GetInt32(4));
    }
}

/// <summary>Seeds synthetic rows directly with AppDbContext. Every value is test data.</summary>
internal sealed class Seeder(string database, string run)
{
    private static readonly PasswordHasherService Hasher = new();
    private int _counter;
    public string Run => run;
    public string Database => database;

    public AppDbContext Db() => SoloMate.LiveCheck.Database.Context(database);

    public async Task<Account> UserAsync(string label, UserRole role = UserRole.Traveler, bool helping = false,
        bool profile = false, bool discovery = false, bool preferences = true)
    {
        var password = "Lc!" + Convert.ToHexString(RandomNumberGenerator.GetBytes(12)) + "x";
        var email = $"livecheck-{run}-{label}-{++_counter}@example.invalid".ToLowerInvariant();
        await using var db = Db();
        var user = new User
        {
            FullName = $"LiveCheck {run} {label}", Email = email, Role = role, IsEmailVerified = true, IsActive = true,
            PasswordHash = Hasher.HashPassword(password), CreatedAt = DateTime.UtcNow
        };
        db.Users.Add(user);
        var now = DateTimeOffset.UtcNow;
        if (preferences)
        {
            db.UserPreferences.Add(new UserPreference
            {
                UserId = user.UserId, ThemeMode = "System", LanguageCode = "en", HelpingModeEnabled = helping,
                UpdatedAtUtc = now.AddMinutes(-5)
            });
            db.NotificationPreferences.Add(new NotificationPreference
            {
                UserId = user.UserId, PushEnabled = true, ConnectMePush = true, ChatPush = true, HelpMePush = true,
                Version = 1, UpdatedAt = now.AddMinutes(-5)
            });
        }
        if (profile)
            db.Set<Profile>().Add(new Profile { UserId = user.UserId, DisplayName = $"LiveCheck {run} {label}", CountryCode = "LK" });
        if (discovery)
            db.Set<DiscoveryPreference>().Add(new DiscoveryPreference
            {
                UserId = user.UserId, DiscoveryEnabled = true, ShowOnlineStatus = false, NearMeEnabled = false, UpdatedAtUtc = now
            });
        await db.SaveChangesAsync();
        return new Account(user.UserId, email, password, role, label);
    }

    public async Task HelperAsync(Guid user, string skill, double lat, double lon)
    {
        await using var db = Db();
        var now = DateTimeOffset.UtcNow;
        db.HelperSkills.Add(new HelperSkill { HelperUserId = user, CategoryCode = skill, CreatedAt = now.AddMinutes(-5) });
        db.HelperAvailabilities.Add(new HelperAvailability
        {
            HelperUserId = user, IsAvailable = true, Latitude = (decimal)lat, Longitude = (decimal)lon,
            LocationCapturedAt = now.AddSeconds(-2), LocationSharingConsent = true, LastAvailabilityAt = now,
            LastHeartbeatAt = now, UpdatedAt = now
        });
        await db.SaveChangesAsync();
    }

    public async Task RefreshHelperAsync(Guid user)
    {
        await using var db = Db();
        var row = await db.HelperAvailabilities.SingleAsync(a => a.HelperUserId == user);
        var now = DateTimeOffset.UtcNow;
        row.LocationCapturedAt = now.AddSeconds(-1);
        row.LastAvailabilityAt = now;
        row.LastHeartbeatAt = now;
        row.UpdatedAt = now;
        await db.SaveChangesAsync();
    }

    /// <summary>District, two locations, three attractions and two interests for Trip Planning.</summary>
    public async Task<TripCatalogue> TripCatalogueAsync()
    {
        await using var db = Db();
        var district = new District { Name = $"LiveCheck District {run}", IsActive = true };
        var start = new Location { DistrictId = district.DistrictId, Name = $"LiveCheck Start {run}", Latitude = 6.9271m, Longitude = 79.8612m, IsActive = true };
        var end = new Location { DistrictId = district.DistrictId, Name = $"LiveCheck End {run}", Latitude = 6.9344m, Longitude = 79.8428m, IsActive = true };
        var culture = new Interest { Name = $"LiveCheck Culture {run}", IsActive = true };
        var nature = new Interest { Name = $"LiveCheck Nature {run}", IsActive = true };
        var attractions = new[]
        {
            new Attraction { DistrictId = district.DistrictId, Name = $"LiveCheck Museum {run}", Description = "Synthetic", Latitude = 6.9300m, Longitude = 79.8600m, DefaultVisitMinutes = 60, IsActive = true },
            new Attraction { DistrictId = district.DistrictId, Name = $"LiveCheck Park {run}", Description = "Synthetic", Latitude = 6.9200m, Longitude = 79.8650m, DefaultVisitMinutes = 45, IsActive = true },
            new Attraction { DistrictId = district.DistrictId, Name = $"LiveCheck Temple {run}", Description = "Synthetic", Latitude = 6.9350m, Longitude = 79.8500m, DefaultVisitMinutes = 30, IsActive = true }
        };
        db.Districts.Add(district);
        db.Locations.AddRange(start, end);
        db.Interests.AddRange(culture, nature);
        db.Attractions.AddRange(attractions);
        db.AttractionInterests.AddRange(
            new AttractionInterest { AttractionId = attractions[0].AttractionId, InterestId = culture.InterestId },
            new AttractionInterest { AttractionId = attractions[1].AttractionId, InterestId = nature.InterestId },
            new AttractionInterest { AttractionId = attractions[2].AttractionId, InterestId = culture.InterestId });
        await db.SaveChangesAsync();
        return new TripCatalogue(district.DistrictId, start.LocationId, end.LocationId,
            attractions.Select(a => a.AttractionId).ToArray(), [culture.InterestId, nature.InterestId]);
    }

    /// <summary>
    /// A saved trip with one day and two stops. Trip creation through the API needs road routing,
    /// which is Unavailable without an approved provider key, so lifecycle routes use seeded trips.
    /// </summary>
    public async Task<Guid> TripAsync(Guid owner, TripCatalogue c, int startInDays, string status = "Saved")
    {
        await using var db = Db();
        var date = DateOnly.FromDateTime(DateTime.UtcNow.Date).AddDays(startInDays);
        var trip = new Trip
        {
            UserId = owner, DistrictId = c.DistrictId, Title = $"LiveCheck trip {run} +{startInDays}",
            StartLocationId = c.StartLocationId, DestinationLocationId = c.EndLocationId,
            StartLocationSource = "manual", DestinationLocationSource = "manual",
            StartDate = date, EndDate = date, Status = status, TravelMode = "DRIVE",
            CreatedAtUtc = DateTimeOffset.UtcNow, UpdatedAtUtc = DateTimeOffset.UtcNow
        };
        var day = new ItineraryDay { TripId = trip.TripId, DayNumber = 1, LocalDate = date, PlannedStartLocal = new TimeOnly(8, 0), IsActive = true };
        db.Trips.Add(trip);
        db.ItineraryDays.Add(day);
        for (var i = 0; i < 2; i++)
            db.TripStops.Add(new TripStop
            {
                TripId = trip.TripId, DayId = day.DayId, AttractionId = c.Attractions[i], SortOrder = i + 1,
                VisitMinutes = 30, StopStatus = "Pending"
            });
        await db.SaveChangesAsync();
        return trip.TripId;
    }

    public async Task<Guid> ActiveCategoryAsync(string slug)
    {
        await using var db = Db();
        var existing = await db.Set<ServiceCategory>().SingleOrDefaultAsync(c => c.Slug == slug);
        if (existing is not null)
        {
            if (!existing.IsActive) { existing.IsActive = true; existing.UpdatedAt = DateTimeOffset.UtcNow; await db.SaveChangesAsync(); }
            return existing.CategoryId;
        }
        var now = DateTimeOffset.UtcNow;
        var category = new ServiceCategory { Name = "LiveCheck " + slug, Slug = slug, IsActive = true, CreatedAt = now, UpdatedAt = now };
        db.Add(category);
        await db.SaveChangesAsync();
        return category.CategoryId;
    }

    public async Task<Guid> ProviderProfileAsync(Guid owner, string status, string label)
    {
        await using var db = Db();
        var now = DateTimeOffset.UtcNow;
        var profile = new ProviderProfile
        {
            OwnerUserId = owner, BusinessName = $"LiveCheck {run} {label}", Description = "Synthetic provider",
            Status = status, SubmittedAt = status == "Draft" ? null : now, UpdatedAt = now
        };
        db.ProviderProfiles.Add(profile);
        await db.SaveChangesAsync();
        return profile.ProviderId;
    }

    public async Task<Guid> ListingAsync(Guid providerId, Guid categoryId, string label, string status = "Draft")
    {
        await using var db = Db();
        var listing = new ProviderListing
        {
            ProviderId = providerId, CategoryId = categoryId, ListingType = "Service", Title = $"LiveCheck {run} {label}",
            Description = "Synthetic listing", Status = status, UpdatedAt = DateTimeOffset.UtcNow
        };
        db.Add(listing);
        await db.SaveChangesAsync();
        return listing.ListingId;
    }

    public async Task<Guid> ListingMediaAsync(Guid listingId)
    {
        await using var db = Db();
        var media = new ListingMedia { ListingId = listingId, StorageKey = $"livecheck/{run}/{Guid.NewGuid():N}", MediaType = "image/png", SortOrder = 1 };
        db.Add(media);
        await db.SaveChangesAsync();
        return media.MediaId;
    }

    public async Task<Guid> ReportAsync(Guid reporter, Guid reported, string origin)
    {
        await using var db = Db();
        var now = DateTimeOffset.UtcNow;
        var report = new Report
        {
            ReporterId = reporter, ReportedUserId = reported, Category = "Test", Origin = origin,
            Details = "LiveCheck synthetic report", Status = "Open", CreatedAt = now, UpdatedAtUtc = now
        };
        db.Reports.Add(report);
        await db.SaveChangesAsync();
        return report.ReportId;
    }

    public async Task<T> QueryAsync<T>(Func<AppDbContext, Task<T>> query)
    {
        await using var db = Db();
        return await query(db);
    }
}

internal sealed record TripCatalogue(Guid DistrictId, Guid StartLocationId, Guid EndLocationId, Guid[] Attractions, Guid[] Interests);
