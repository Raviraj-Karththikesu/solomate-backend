using System.Security.Claims;
using System.Text.Json;
using System.Reflection;
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.Controllers;
using Solo_Mate_backend.DTOs;
using Solo_Mate_backend.DTOs.Administration;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Exceptions;
using Solo_Mate_backend.Interfaces.Repositories;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Interfaces.Services;
using Solo_Mate_backend.Services.Administration;

namespace SoloMate.Administration.Tests;

internal static class AccountStatusComponents
{
    private static readonly byte[] Version = [0, 0, 0, 0, 0, 0, 0, 1];

    private static UserStatusRequest Request(string status = "Restricted", string reason = "Reviewed", byte[]? version = null) =>
        new() { TargetStatus = status, Reason = reason, ExpectedVersion = version ?? Version };

    internal static async Task RunAsync()
    {
        var actor = Guid.NewGuid();
        var family = Guid.NewGuid();
        var target = new User { Role = UserRole.Traveler, RowVersion = Version };
        var restriction = new AccountRestriction { UserId = target.UserId, AdminUserId = actor };
        var approved = new AccountStatusPolicy(RestorationApproved: true);
        void Validate(string status, AccountRestriction? open = null, AccountStatusPolicy? policy = null) =>
            (policy ?? approved).Validate(actor, target, Request(status), open);

        Validate("Restricted");
        Program.Check(true, "eligible active traveler passes suspension policy");
        Reject(AdminFailure.Forbidden, () => approved.Validate(target.UserId, target, Request(), null), "self target");
        foreach (var role in new[] { UserRole.ServiceProvider, UserRole.SystemAdministrator, (UserRole)99 })
        {
            target.Role = role;
            Reject(AdminFailure.Forbidden, () => Validate("Restricted"), $"protected role {role} suspension");
            Reject(AdminFailure.Forbidden, () => Validate("Active", restriction), $"protected role {role} restoration");
        }
        target.Role = UserRole.Traveler;
        Reject(AdminFailure.Conflict, () => approved.Validate(actor, target, Request(version: new byte[8]), null),
            "stale target rowversion");
        Reject(AdminFailure.Conflict, () => Validate("Restricted", restriction), "duplicate open restriction");
        Validate("Restricted", policy: new());
        Program.Check(true, "approved suspension uses the default policy");
        Reject(AdminFailure.Conflict, () => Validate("Active"), "already active");
        target.IsActive = false;
        Reject(AdminFailure.Conflict, () => Validate("Active"), "inactive without administrative restriction");
        Reject(AdminFailure.Conflict, () => Validate("Restricted"), "inactive cannot be suspended");
        Reject(AdminFailure.Unavailable, () => Validate("Active", restriction, new()), "default gate denies restoration");
        Validate("Active", restriction);
        Program.Check(true, "inactive traveler with open restriction proceeds to audit proof check");
        restriction.EndedAt = DateTimeOffset.UtcNow;
        Reject(AdminFailure.Conflict, () => Validate("Active", restriction), "closed history cannot restore");
        Reject(AdminFailure.Conflict, () => Validate("Active", new AccountRestriction { UserId = actor }),
            "another account's restriction cannot restore");
        restriction.EndedAt = null;
        restriction.RowVersion = [0, 0, 0, 0, 0, 0, 0, 2];
        var proof = AccountStatusPolicy.SuspensionCorrelation(target, restriction);
        target.RowVersion = new byte[8];
        Program.Check(AccountStatusPolicy.SuspensionCorrelation(target, restriction) != proof, "later user write invalidates proof");
        target.RowVersion = Version;
        restriction.RowVersion = new byte[8];
        Program.Check(AccountStatusPolicy.SuspensionCorrelation(target, restriction) != proof, "later restriction write invalidates proof");

        var controller = typeof(AdminUsersController);
        var patch = controller.GetMethod(nameof(AdminUsersController.ChangeStatus))!;
        Program.Check(controller.GetCustomAttribute<RouteAttribute>()?.Template == "api/v1/admin/users" &&
            patch.GetCustomAttribute<HttpPatchAttribute>()?.Template == "{userId:guid}/status", "PATCH status route");
        Program.Check(controller.GetCustomAttribute<AuthorizeAttribute>()?.Roles == "SYSTEM_ADMINISTRATOR" &&
            patch.GetCustomAttribute<AllowAnonymousAttribute>() == null, "status action requires administrator authorization");

        var store = new Fixture();
        var service = new AdminAccountStatusService(store, store);
        ClaimsPrincipal Principal(string role = "SYSTEM_ADMINISTRATOR", bool authenticated = true,
            bool includeFamily = true, bool duplicate = false)
        {
            List<Claim> claims = [new("sub", actor.ToString()), new("role", role)];
            if (includeFamily) claims.Add(new("sid", family.ToString()));
            if (duplicate) claims.Add(new("sid", Guid.NewGuid().ToString()));
            return new(new ClaimsIdentity(claims, authenticated ? "Bearer" : null, "sub", "role"));
        }
        async Task Denied(ClaimsPrincipal principal, Guid id, UserStatusRequest request, AdminFailure failure, string name)
        {
            try { await service.ChangeAsync(principal, id, request, default); }
            catch (AdminRequestException e) when (e.Failure == failure) { Program.Check(store.Writes == 0, name); return; }
            throw new Exception(name);
        }
        await Denied(Principal(authenticated: false), target.UserId, Request(), AdminFailure.Forbidden, "anonymous principal");
        await Denied(Principal("TRAVELER"), target.UserId, Request(), AdminFailure.Forbidden, "traveler principal");
        await Denied(Principal(includeFamily: false), target.UserId, Request(), AdminFailure.Forbidden, "missing JWT family");
        await Denied(Principal(duplicate: true), target.UserId, Request(), AdminFailure.Forbidden, "ambiguous JWT family");
        store.Eligible = false;
        await Denied(Principal(), target.UserId, Request(), AdminFailure.Forbidden, "administrator lost eligibility");
        store.Eligible = true;
        await Denied(Principal(), actor, Request(), AdminFailure.Forbidden, "self route blocked before writing");
        await Denied(Principal(), Guid.Empty, Request(), AdminFailure.InvalidInput, "empty route target");
        foreach (var invalid in new[] { Request("Other"), Request(reason: "  "), Request(reason: new string('a', 1001)),
            Request(version: new byte[7]), Request(version: new byte[9]), new UserStatusRequest { Reason = "review" } })
            await Denied(Principal(), target.UserId, invalid, AdminFailure.InvalidInput, "invalid DTO rejected before writing");
        try
        {
            JsonSerializer.Deserialize<UserStatusRequest>("""{"administratorId":"client-supplied"}""");
            throw new Exception("Unexpected JSON field accepted.");
        }
        catch (JsonException) { Program.Check(true, "overposting rejected by DTO"); }

        var dto = await service.ChangeAsync(Principal(), target.UserId, Request(), default);
        Program.Check(store.LastActor == actor && store.LastFamily == family && dto.UserId == target.UserId,
            "mutation forwards authenticated actor, family and route target");
        store.Missing = true;
        try { await service.ChangeAsync(Principal(), target.UserId, Request(), default); throw new Exception("Missing target accepted."); }
        catch (NotFoundException) { Program.Check(true, "missing target uses existing 404 contract"); }
        var auditService = new AdminAuditService(store);
        foreach (var action in new[] { "UserSuspended", "UserReactivated" })
        {
            var filter = new AdminAuditListQuery { Action = action, TargetType = "User", TargetId = target.UserId };
            await auditService.GetAuditEventsAsync(Principal(), filter);
            Program.Check(store.LastAuditFilter == filter, $"audit history accepts {action} for User");
        }
        TestGuard();
        TestAuditStorage();
        await TestApiAsync(Principal(), target.UserId, service, store);
    }

    private static void TestAuditStorage()
    {
        var target = new User { RowVersion = Convert.FromHexString("00AB0123456789EF") };
        var restriction = new AccountRestriction
        {
            RestrictionId = Guid.Parse("f1234567-abcd-4321-8700-0123456789ab"),
            UserId = target.UserId, RowVersion = Convert.FromHexString("00112233445566FE")
        };
        var correlation = AccountStatusPolicy.SuspensionCorrelation(target, restriction);
        Program.Check(correlation == "f1234567abcd432187000123456789ab:00AB0123456789EF:00112233445566FE",
            "canonical restriction and rowversion encoding preserves leading zeros");
        using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer().Options);
        var column = db.Model.FindEntityType(typeof(AdminAuditEvent))!.FindProperty(nameof(AdminAuditEvent.CorrelationId))!;
        Program.Check(column.GetColumnType() == "nvarchar(100)" && column.GetMaxLength() == 100 &&
            correlation.Length == 66 && restriction.RestrictionId.ToString("N").Length == 32,
            "both account audit correlations fit the Release 08 SQL Server column");
        restriction.RowVersion = [];
        Reject(AdminFailure.Conflict, () => AccountStatusPolicy.SuspensionCorrelation(target, restriction),
            "missing generated restriction version cannot produce a suspension correlation");
    }

    private static async Task TestApiAsync(ClaimsPrincipal principal, Guid targetId, AdminAccountStatusService service, Fixture store)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Development" });
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddDbContext<AppDbContext>(); // No SQL provider or connection in this fixture.
        builder.Services.AddAdministration(new AdminReportScope([]));
        AdminTestHost.AddTestJwt(builder.Services);
        builder.Services.AddControllers().AddApplicationPart(typeof(AdminUsersController).Assembly)
            .ConfigureApplicationPartManager(parts => parts.FeatureProviders.Add(new AdminTestControllers()));
        builder.Services.AddEndpointsApiExplorer();
        builder.Services.AddSwaggerGen();
        builder.Services.AddAuthorization();
        await using var app = builder.Build();
        app.UseSwagger();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        await app.StartAsync();
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        using var document = JsonDocument.Parse(await client.GetStringAsync("/swagger/v1/swagger.json"));
        var patch = document.RootElement.GetProperty("paths").GetProperty("/api/v1/admin/users/{userId}/status").GetProperty("patch");
        var schema = patch.GetProperty("requestBody").GetProperty("content").GetProperty("application/json").GetProperty("schema");
        Program.Check(schema.GetProperty("$ref").GetString() == "#/components/schemas/UserStatusRequest",
            "Swagger PATCH accepts the existing status request");
        using var anonymous = await client.PatchAsJsonAsync($"/api/v1/admin/users/{targetId}/status", Request());
        Program.Check(anonymous.StatusCode == HttpStatusCode.Unauthorized, "anonymous HTTP PATCH returns 401");
        using var scope = app.Services.CreateScope();
        var controller = new AdminUsersController(scope.ServiceProvider.GetRequiredService<IAdminUserService>())
        {
            ControllerContext = new ControllerContext { HttpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext { User = principal } }
        };
        store.Missing = false;
        var result = await controller.ChangeStatus(targetId, Request(), service, default);
        Program.Check(result.Result is OkObjectResult { Value: ApiResponse<UserAdminDto> envelope } &&
            envelope.Success && envelope.Data?.UserId == targetId, "controller returns updated user in approved success envelope");
        await app.StopAsync();
    }

    private static void Reject(AdminFailure expected, Action run, string name)
    {
        try { run(); }
        catch (AdminRequestException e) when (e.Failure == expected) { Program.Check(true, name); return; }
        throw new Exception(name);
    }

    private static void TestGuard()
    {
        const string prefix = "Administration:ApprovedDatabase:";
        var id = Guid.NewGuid();
        var values = new Dictionary<string, string?>
        {
            [prefix + "DataSource"] = "component-endpoint", [prefix + "ServerName"] = "component-instance",
            [prefix + "DatabaseName"] = "component-catalog", [prefix + "DatabaseGuid"] = id.ToString("D")
        };
        AdministrationDatabaseGuard Load() => new(new ConfigurationBuilder().AddInMemoryCollection(values).Build());
        void Refuses(Action run, string name)
        {
            try { run(); }
            catch (InvalidOperationException) { Program.Check(true, name); return; }
            throw new Exception(name);
        }
        var guard = Load();
        foreach (var key in values.Keys.ToArray())
        {
            var saved = values[key];
            values[key] = null;
            Refuses(() => Load(), "missing " + key);
            values[key] = saved;
        }
        values[prefix + "DatabaseGuid"] = Guid.Empty.ToString();
        Refuses(() => Load(), "empty database GUID");
        values[prefix + "DatabaseGuid"] = "17";
        Refuses(() => Load(), "numeric database ID cannot serve as GUID");
        values[prefix + "DatabaseGuid"] = id.ToString();
        values[prefix + "DatabaseName"] = "master";
        Refuses(() => Load(), "system catalog rejected");
        const string connection = "Server=component-endpoint;Database=component-catalog";
        guard.ValidateConnection(connection);
        guard.ValidateIdentity("component-instance", "component-catalog", id);
        Program.Check(true, "explicit endpoint and live identity match");
        foreach (var bad in new[] { "", "bad format", connection.Replace("component-endpoint", "other"),
            connection.Replace("component-catalog", "other"), connection + ";AttachDBFilename=file.mdf",
            connection + ";Failover Partner=alternate" })
            Refuses(() => guard.ValidateConnection(bad), "unauthorized connection rejected");
        Refuses(() => guard.ValidateIdentity("other", "component-catalog", id), "live server mismatch");
        Refuses(() => guard.ValidateIdentity("component-instance", "other", id), "live catalog mismatch");
        Refuses(() => guard.ValidateIdentity("component-instance", "component-catalog", Guid.NewGuid()), "live GUID mismatch");
        using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer().Options);
        var inventory = db.Database.GetMigrations().ToArray(); // Assembly metadata only.
        AdministrationDatabaseGuard.ValidateMigrations(inventory);
        Program.Check(inventory.Length == 12, "guard matches all twelve merged migration IDs");
        Refuses(() => AdministrationDatabaseGuard.ValidateMigrations(inventory.SkipLast(1)), "Release 07 rejected");
        Refuses(() => AdministrationDatabaseGuard.ValidateMigrations(inventory.Append("Extra")), "extra migration rejected");
        Refuses(() => AdministrationDatabaseGuard.ValidateMigrations(inventory.Skip(1).Prepend("Other")), "wrong eight rejected");
    }

    private sealed class Fixture : IAdminAccountStatusRepository, IAdminAuditRepository
    {
        public bool Eligible = true;
        public bool Missing;
        public int Writes;
        public Guid LastActor, LastFamily;
        public AdminAuditListQuery? LastAuditFilter;
        public Task<bool> IsActiveAdministratorAsync(Guid id, CancellationToken ct) => Task.FromResult(Eligible);
        public Task<UserAdminDto?> ChangeAsync(Guid actor, Guid family, Guid id, UserStatusRequest request, CancellationToken ct)
        {
            Writes++;
            LastActor = actor;
            LastFamily = family;
            return Task.FromResult(Missing ? null : new UserAdminDto { UserId = id });
        }
        public Task<(IReadOnlyList<AuditEventDto> Items, int TotalCount)> GetAuditEventsAsync(
            AdminAuditListQuery query, CancellationToken ct)
        {
            LastAuditFilter = query;
            return Task.FromResult<(IReadOnlyList<AuditEventDto>, int)>(([], 0));
        }
    }
}
