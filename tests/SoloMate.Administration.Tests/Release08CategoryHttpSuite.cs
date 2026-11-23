using System.Data;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Solo_Mate_backend.Controllers.Administration;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.DTOs.Administration;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Middleware;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Repositories;
using Solo_Mate_backend.Services.Administration;
using Solo_Mate_backend.Services.Administration.Policies;

namespace SoloMate.Administration.Tests;

internal static class Release08CategoryHttpSuite
{
    private const string Route = "/api/v1/admin/service-categories";

    private static readonly JsonSerializerOptions JsonOptions =
        new(JsonSerializerDefaults.Web);

    private static int passed;

    private static void Check(bool condition, string name)
    {
        if (!condition)
            throw new InvalidOperationException("Failed: " + name);

        passed++;
        Console.WriteLine("PASS " + name);
    }

    private static async Task<JsonElement> RequestAsync(
        HttpClient client,
        HttpMethod method,
        string path,
        string? token,
        HttpStatusCode expected,
        string label,
        object? body = null,
        bool readJson = false)
    {
        using var request = new HttpRequestMessage(method, path);

        if (token is not null)
            request.Headers.Authorization =
                new AuthenticationHeaderValue("Bearer", token);

        if (body is not null)
            request.Content = JsonContent.Create(body);

        using var response = await client.SendAsync(request);

        Check(response.StatusCode == expected,
            $"{label}; expected {(int)expected}, actual {(int)response.StatusCode}");

        if (readJson)
            return await response.Content.ReadFromJsonAsync<JsonElement>();

        return default;
    }

    private static AdminCategoryDto Category(JsonElement json) =>
        json.Deserialize<AdminCategoryDto>(JsonOptions)
        ?? throw new InvalidOperationException("Missing category response.");

    internal static async Task RunAsync()
    {
        passed = 0;

        var keyBytes = RandomNumberGenerator.GetBytes(64);
        var signingKey = Convert.ToBase64String(keyBytes);
        CryptographicOperations.ZeroMemory(keyBytes);

        using var fixture = new Release08Fixture(signingKey);
        using var coordinator = await fixture.OpenAsync();

        await Release08Target.LockRunAsync(coordinator.Db);
        await Release08Target.VerifyBaselineAsync(coordinator.Db);

        var run = Guid.NewGuid().ToString("N");
        var approved = "j39-http-" + run;
        var denied = approved + "-denied";

        string[] slugs = [approved, denied];

        User Account(string label, UserRole role) => new()
        {
            Email = label + "-" + run + "@example.invalid",
            FullName = "Category HTTP fixture " + run,
            PasswordHash = fixture.PasswordHash,
            Role = role,
            IsActive = true,
            IsEmailVerified = true
        };

        var admin = Account("admin", UserRole.SystemAdministrator);
        var traveler = Account("traveler", UserRole.Traveler);
        var provider = Account("provider", UserRole.ServiceProvider);

        User[] users = [admin, traveler, provider];

        var profile = new ProviderProfile
        {
            ProviderId = Guid.NewGuid(),
            OwnerUserId = provider.UserId,
            BusinessName = "Category HTTP fixture " + run,
            Status = "Draft"
        };

        var listingId = Guid.NewGuid();

        try
        {
            using (var seed = await fixture.OpenAsync())
            {
                seed.Db.Users.AddRange(users);
                seed.Db.ProviderProfiles.Add(profile);
                await seed.Db.SaveChangesAsync();
            }

            async Task<string> LoginAsync(User user)
            {
                using var request = await fixture.OpenAsync();

                return (await request.LoginAsync(
                    user, fixture.Password)).AccessToken;
            }

            var adminToken = await LoginAsync(admin);
            var travelerToken = await LoginAsync(traveler);
            var providerToken = await LoginAsync(provider);

            Check(true, "real Authentication service issued test JWTs");

            var connection = coordinator.Db.Database
                .GetDbConnection().ConnectionString;

            var builder = WebApplication.CreateBuilder(
                new WebApplicationOptions
                {
                    EnvironmentName = "Development",
                    Args = []
                });

            builder.Logging.ClearProviders();

            builder.WebHost.UseUrls("http://127.0.0.1:0");

            builder.Configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Administration:ApprovedCategorySlugs:0"] = approved
                });

            builder.Services.AddDbContext<AppDbContext>(
                options => options.UseSqlServer(connection));

            builder.Services.AddAdministration(
                new AdminReportScope([]));

            AdminTestHost.AddTestJwt(builder.Services, signingKey);

            builder.Services.AddAuthorization();
            builder.Services.AddEndpointsApiExplorer();
            builder.Services.AddSwaggerGen();

            var mvc = builder.Services
                .AddControllers()
                .AddApplicationPart(
                    typeof(AdminCategoriesController).Assembly);

            var ordinary = new ControllerFeature();
            mvc.PartManager.PopulateFeature(ordinary);

            Check(!ordinary.Controllers.Any(
                t => t.AsType() == typeof(AdminCategoriesController)),
                "normal MVC discovery excludes category administration");

            mvc.ConfigureApplicationPartManager(parts =>
            {
                parts.FeatureProviders.Add(new AdminTestControllers());
                parts.FeatureProviders.Add(
                    new DevelopmentCategoryControllers());
            });

            await using (var app = builder.Build())
            {
                app.UseMiddleware<ExceptionMiddleware>();

                // Verify and retain the exact approved connection
                // for each request in this isolated test host.
                app.Use(async (context, next) =>
                {
                    await Release08Target.OpenAsync(
                        context.RequestServices
                            .GetRequiredService<AppDbContext>());

                    await next(context);
                });

                app.UseSwagger();
                app.UseAuthentication();
                app.UseAuthorization();
                app.MapControllers();

                try
                {
                    await app.StartAsync();

                    var address = new Uri(app.Urls.Single());

                    if (address.Host != "127.0.0.1")
                        throw new InvalidOperationException(
                            "Non-loopback HTTP test host refused.");

                    using var client = new HttpClient
                    {
                        BaseAddress = address,
                        Timeout = TimeSpan.FromSeconds(30)
                    };

                    Check(true, "isolated loopback HTTP host started");

                    var swagger = await client.GetStringAsync(
                        "/swagger/v1/swagger.json");

                    using (var document = JsonDocument.Parse(swagger))
                    {
                        var paths = document.RootElement.GetProperty("paths");

                        Check(paths.GetProperty(Route).TryGetProperty(
                                "get", out _) &&
                            paths.GetProperty(Route).TryGetProperty(
                                "post", out _) &&
                            paths.GetProperty(Route + "/{id}").TryGetProperty(
                                "get", out _) &&
                            paths.GetProperty(Route + "/{id}").TryGetProperty(
                                "patch", out _) &&
                            paths.GetProperty(Route + "/{id}/status")
                                .TryGetProperty("patch", out _),
                            "all five category endpoints exposed in Swagger");
                    }

                    var create = new
                    {
                        name = "Category HTTP " + run,
                        slug = approved
                    };

                    await RequestAsync(client, HttpMethod.Get,
                        Route, null, HttpStatusCode.Unauthorized,
                        "anonymous category read");

                    await RequestAsync(client, HttpMethod.Post,
                        Route, null, HttpStatusCode.Unauthorized,
                        "anonymous category write", create);

                    await RequestAsync(client, HttpMethod.Get,
                        Route, "invalid-test-token",
                        HttpStatusCode.Unauthorized,
                        "invalid bearer rejected");

                    foreach (var token in new[]
                    {
                        travelerToken, providerToken
                    })
                    {
                        await RequestAsync(client, HttpMethod.Get,
                            Route, token, HttpStatusCode.Forbidden,
                            "non-admin category read denied");

                        await RequestAsync(client, HttpMethod.Post,
                            Route, token, HttpStatusCode.Forbidden,
                            "non-admin category creation denied", create);
                    }

                    await RequestAsync(client, HttpMethod.Post,
                        Route, adminToken, HttpStatusCode.BadRequest,
                        "blank name rejected",
                        new { name = "   ", slug = approved });

                    await RequestAsync(client, HttpMethod.Post,
                        Route, adminToken, HttpStatusCode.BadRequest,
                        "invalid slug rejected",
                        new { name = "Test", slug = "INVALID--SLUG" });

                    await RequestAsync(client, HttpMethod.Post,
                        Route, adminToken, HttpStatusCode.BadRequest,
                        "overposted active status rejected",
                        new
                        {
                            name = "Test",
                            slug = approved,
                            isActive = true
                        });

                    var category = Category(
                        await RequestAsync(client, HttpMethod.Post,
                            Route, adminToken, HttpStatusCode.Created,
                            "administrator category creation",
                            create, readJson: true));

                    Check(category.CategoryId != Guid.Empty &&
                        !category.IsActive &&
                        category.Slug == approved &&
                        category.Version.Length == 8,
                        "created category inactive and versioned");

                    var detailRoute = Route + "/" + category.CategoryId;
                    var statusRoute = detailRoute + "/status";

                    var detail = Category(
                        await RequestAsync(client, HttpMethod.Get,
                            detailRoute, adminToken, HttpStatusCode.OK,
                            "administrator category detail",
                            readJson: true));

                    Check(detail.CategoryId == category.CategoryId &&
                        detail.Version.SequenceEqual(category.Version),
                        "category detail matches creation result");

                    var page = await RequestAsync(client, HttpMethod.Get,
                        Route + "?search=" + approved +
                            "&isActive=false&page=1&pageSize=20",
                        adminToken, HttpStatusCode.OK,
                        "category search and pagination",
                        readJson: true);

                    Check(page.GetProperty("totalCount").GetInt32() == 1 &&
                        page.GetProperty("items").GetArrayLength() == 1,
                        "category pagination content verified");

                    await RequestAsync(client, HttpMethod.Get,
                        Route + "?page=2147483647&pageSize=100",
                        adminToken, HttpStatusCode.BadRequest,
                        "overflow pagination rejected");

                    await RequestAsync(client, HttpMethod.Get,
                        Route + "/" + Guid.NewGuid(), adminToken,
                        HttpStatusCode.NotFound,
                        "unknown category returns 404");

                    await RequestAsync(client, HttpMethod.Post,
                        Route, adminToken, HttpStatusCode.Conflict,
                        "duplicate slug returns 409", create);

                    foreach (var token in new[]
                    {
                        travelerToken, providerToken
                    })
                    {
                        await RequestAsync(client, HttpMethod.Patch,
                            detailRoute, token, HttpStatusCode.Forbidden,
                            "non-admin category edit denied",
                            new
                            {
                                name = "Unauthorized",
                                expectedVersion = category.Version
                            });

                        await RequestAsync(client, HttpMethod.Patch,
                            statusRoute, token, HttpStatusCode.Forbidden,
                            "non-admin activation denied",
                            new
                            {
                                isActive = true,
                                expectedVersion = category.Version
                            });
                    }

                    await RequestAsync(client, HttpMethod.Patch,
                        detailRoute, adminToken, HttpStatusCode.BadRequest,
                        "short Base64 rowversion rejected",
                        new
                        {
                            name = "Invalid",
                            expectedVersion = Convert.ToBase64String(
                                new byte[7])
                        });

                    await RequestAsync(client, HttpMethod.Patch,
                        detailRoute, adminToken, HttpStatusCode.BadRequest,
                        "malformed Base64 rowversion rejected",
                        new
                        {
                            name = "Invalid",
                            expectedVersion = "not-base64"
                        });

                    var originalVersion = category.Version;

                    category = Category(
                        await RequestAsync(client, HttpMethod.Patch,
                            detailRoute, adminToken, HttpStatusCode.OK,
                            "administrator category update",
                            new
                            {
                                name = "Updated " + run,
                                expectedVersion = originalVersion
                            }, readJson: true));

                    Check(category.Slug == approved &&
                        category.Name == "Updated " + run &&
                        !category.Version.SequenceEqual(originalVersion),
                        "update preserves slug and advances version");

                    await RequestAsync(client, HttpMethod.Patch,
                        detailRoute, adminToken, HttpStatusCode.Conflict,
                        "stale HTTP update returns 409",
                        new
                        {
                            name = "Stale",
                            expectedVersion = originalVersion
                        });

                    var blocked = Category(
                        await RequestAsync(client, HttpMethod.Post,
                            Route, adminToken, HttpStatusCode.Created,
                            "unapproved category created inactive",
                            new
                            {
                                name = "Blocked " + run,
                                slug = denied
                            }, readJson: true));

                    await RequestAsync(client, HttpMethod.Patch,
                        Route + "/" + blocked.CategoryId + "/status",
                        adminToken, HttpStatusCode.Conflict,
                        "unapproved activation returns 409",
                        new
                        {
                            isActive = true,
                            expectedVersion = blocked.Version
                        });

                    async Task<AdminCategoryDto> ChangeStatus(
                        AdminCategoryDto item, bool active)
                    {
                        return Category(
                            await RequestAsync(client, HttpMethod.Patch,
                                Route + "/" + item.CategoryId + "/status",
                                adminToken, HttpStatusCode.OK,
                                active ? "category activated" :
                                    "category deactivated",
                                new
                                {
                                    isActive = active,
                                    expectedVersion = item.Version
                                }, readJson: true));
                    }

                    category = await ChangeStatus(category, true);

                    Check(category.IsActive,
                        "allowlisted activation persisted in response");

                    await RequestAsync(client, HttpMethod.Patch,
                        statusRoute, adminToken, HttpStatusCode.Conflict,
                        "duplicate activation returns 409",
                        new
                        {
                            isActive = true,
                            expectedVersion = category.Version
                        });

                    category = await ChangeStatus(category, false);

                    Check(!category.IsActive,
                        "unlinked category deactivated");

                    category = await ChangeStatus(category, true);

                    using (var seed = await fixture.OpenAsync())
                    {
                        seed.Db.ProviderListings.Add(new ProviderListing
                        {
                            ListingId = listingId,
                            ProviderId = profile.ProviderId,
                            CategoryId = category.CategoryId,
                            ListingType = "Test",
                            Title = "Category fixture " + run,
                            Status = "Draft"
                        });

                        await seed.Db.SaveChangesAsync();
                    }

                    await RequestAsync(client, HttpMethod.Patch,
                        statusRoute, adminToken, HttpStatusCode.Conflict,
                        "linked listing prevents HTTP deactivation",
                        new
                        {
                            isActive = false,
                            expectedVersion = category.Version
                        });

                    await RequestAsync(client, HttpMethod.Get,
                        "/api/v1/admin/audit-events" +
                            "?action=ServiceCategoryCreated" +
                            "&targetType=ServiceCategory",
                        adminToken, HttpStatusCode.OK,
                        "category audit filters accepted");

                    // Fault occurs after EF has executed the category
                    // and audit saves, before the outer transaction commits.
                    var probe = new CategoryAuditRollbackProbe();

                    var options = new DbContextOptionsBuilder<AppDbContext>()
                        .UseSqlServer(connection)
                        .AddInterceptors(probe)
                        .Options;

                    await using (var faultDb = new AppDbContext(options))
                    {
                        await Release08Target.OpenAsync(faultDb);

                        var repository = new AdminCategoryRepository(
                            faultDb, new AdminCategoryPolicy([approved]));

                        var caught = false;

                        try
                        {
                            await repository.UpdateAsync(
                                admin.UserId, category.CategoryId,
                                new AdminCategoryUpdateRequest
                                {
                                    Name = "Must roll back " + run,
                                    ExpectedVersion = category.Version
                                }, default);
                        }
                        catch (CategoryAuditRollbackFault)
                        {
                            caught = true;
                        }

                        Check(caught && probe.Fired,
                            "controlled post-save pre-commit failure injected");
                    }

                    using (var read = await fixture.OpenAsync())
                    {
                        var db = read.Db;

                        var stored = await db.ServiceCategories
                            .AsNoTracking()
                            .SingleAsync(c =>
                                c.CategoryId == category.CategoryId);

                        Check(stored.Name == category.Name &&
                            stored.IsActive == category.IsActive &&
                            stored.RowVersion.SequenceEqual(category.Version),
                            "failed transaction rolled back category and version");

                        var audits = await db.AdminAuditEvents
                            .AsNoTracking()
                            .Where(e => e.TargetType == "ServiceCategory")
                            .ToListAsync();

                        var primary = audits.Where(e =>
                            e.TargetId == category.CategoryId).ToArray();

                        Check(primary.Length == 5 &&
                            primary.Count(e =>
                                e.Action == "ServiceCategoryUpdated") == 1,
                            "failed transaction created no extra audit");

                        Check(audits.Count == 6 &&
                            audits.All(e =>
                                e.ActorUserId == admin.UserId),
                            "only successful category operations audited");

                        Check(await db.ProviderListings.AnyAsync(l =>
                            l.ListingId == listingId &&
                            l.CategoryId == category.CategoryId &&
                            l.Status == "Draft"),
                            "linked listing preserved after failed mutation");
                    }

                    var afterFailure = Category(
                        await RequestAsync(client, HttpMethod.Get,
                            detailRoute, adminToken, HttpStatusCode.OK,
                            "category remains readable after rollback",
                            readJson: true));

                    Check(afterFailure.Version.SequenceEqual(
                        category.Version),
                        "HTTP confirms original version after rollback");
                }
                finally
                {
                    await app.StopAsync();
                    Console.WriteLine("PASS: Loopback test host stopped.");
                }
            }
        }
        finally
        {
            using var cleanup = await fixture.OpenAsync();
            var db = cleanup.Db;

            await using (var tx =
                await db.Database.BeginTransactionAsync(
                    IsolationLevel.Serializable))
            {
                var ids = users.Select(u => u.UserId).ToArray();

                var storedUsers = await db.Users
                    .Where(u => ids.Contains(u.UserId))
                    .Select(u => new { u.UserId, u.Email })
                    .ToListAsync();

                if (storedUsers.Any(row => !users.Any(u =>
                    u.UserId == row.UserId && u.Email == row.Email)))
                    throw new InvalidOperationException(
                        "Unexpected fixture ownership.");

                var categoryIds = await db.ServiceCategories
                    .Where(c => slugs.Contains(c.Slug))
                    .Select(c => c.CategoryId)
                    .ToArrayAsync();

                await db.AdminAuditEvents.Where(e =>
                    e.ActorUserId == admin.UserId &&
                    e.TargetType == "ServiceCategory" &&
                    e.TargetId.HasValue &&
                    categoryIds.Contains(e.TargetId.Value))
                    .ExecuteDeleteAsync();

                await db.ProviderListings.Where(l =>
                    l.ListingId == listingId &&
                    l.ProviderId == profile.ProviderId &&
                    categoryIds.Contains(l.CategoryId))
                    .ExecuteDeleteAsync();

                await db.ProviderProfiles.Where(p =>
                    p.ProviderId == profile.ProviderId &&
                    p.OwnerUserId == provider.UserId)
                    .ExecuteDeleteAsync();

                await db.ServiceCategories.Where(c =>
                    categoryIds.Contains(c.CategoryId) &&
                    slugs.Contains(c.Slug))
                    .ExecuteDeleteAsync();

                await db.AuthAuditEvents.Where(e =>
                    e.UserId.HasValue &&
                    ids.Contains(e.UserId.Value))
                    .ExecuteDeleteAsync();

                await db.RefreshSessions.Where(s =>
                    ids.Contains(s.UserId))
                    .ExecuteDeleteAsync();

                await db.Users.Where(u => ids.Contains(u.UserId))
                    .ExecuteDeleteAsync();

                await tx.CommitAsync();
            }

            await Release08Target.VerifyBaselineAsync(db);

            Console.WriteLine(
                "PASS: Run-owned HTTP fixtures removed; baseline restored.");
        }

        Console.WriteLine(
            $"CATEGORY HTTP AND ROLLBACK CHECKS PASSED: {passed}");
    }
}

internal sealed class CategoryAuditRollbackFault : Exception;

internal sealed class CategoryAuditRollbackProbe
    : SaveChangesInterceptor
{
    internal bool Fired { get; private set; }

    public override ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData,
        int result,
        CancellationToken cancellationToken = default)
    {
        if (eventData.Context is not null &&
            eventData.Context.ChangeTracker
                .Entries<AdminAuditEvent>()
                .Any(e =>
                    e.Entity.TargetType == "ServiceCategory" &&
                    e.Entity.Action == "ServiceCategoryUpdated"))
        {
            Fired = true;
            throw new CategoryAuditRollbackFault();
        }

        return base.SavedChangesAsync(
            eventData, result, cancellationToken);
    }
}
