using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.DTOs.Administration;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Interfaces.Services.Authentication;
using Solo_Mate_backend.Models;

namespace SoloMate.Administration.Tests;

internal static class Program
{
    private static int passed;
    internal static void Check(bool ok, string name)
    {
        if (!ok) throw new InvalidOperationException("Failed: " + name);
        passed++;
        Console.WriteLine("PASS " + name);
    }

    private static User Account(string name, UserRole role) => new()
    {
        FullName = name, Role = role, Email = name + "@example.invalid", IsEmailVerified = true
    };

    internal static async Task Main(string[] args)
    {
        if (args is ["--release08-moderation"])
        {
            await Release08AccountSuite.RunHttpAsync(moderation: true);
            Console.WriteLine($"{passed} report and provider checks passed.");
            return;
        }

        if (args is ["--release08-http"])
        {
            await Release08AccountSuite.RunHttpAsync();
            Console.WriteLine($"{passed} authenticated HTTP and database checks passed.");
            return;
        }

        if (args is ["--release08-category-http"])
        {
            await Release08CategoryHttpSuite.RunAsync();
            return;
        }

        if (args is ["--release08-categories"])
        {
            await Release08CategorySuite.RunAsync();
            return;
        }

        if (args is ["--release08-check"])
        {
            using var fixture = new Release08Fixture();
            using var request = await fixture.OpenAsync();
            await Release08Target.VerifyBaselineAsync(request.Db);
            Console.WriteLine("Release 08 target, migration history and empty baseline verified (read only).");
            return;
        }
        if (args is ["--release08-sql"])
        {
            await Release08AccountSuite.RunAsync();
            return;
        }
        if (args is ["--account-components"])
        {
            await AccountStatusComponents.RunAsync();
            Console.WriteLine($"{passed} database-independent administration checks passed.");
            return;
        }
        if (args.Length != 0) throw new ArgumentException("Unknown administration test selection.");

        var database = await IsolatedDatabase.CreateAsync();
        await using var app = await AdminTestHost.StartAsync(database);
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var signer = scope.ServiceProvider.GetRequiredService<IJwtTokenService>();
        var admin = Account("Administrator", UserRole.SystemAdministrator);
        var traveler = Account("Traveler", UserRole.Traveler);
        var owner = Account("Provider", UserRole.ServiceProvider);
        db.Users.AddRange(admin, traveler, owner);
        string Issue(User user)
        {
            var session = new RefreshSession
            {
                UserId = user.UserId, TokenFamilyId = Guid.NewGuid(), TokenHash = RandomNumberGenerator.GetBytes(32),
                ExpiresAt = DateTime.UtcNow.AddDays(1)
            };
            db.RefreshSessions.Add(session);
            return signer.GenerateAccessToken(user, session.TokenFamilyId).AccessToken;
        }

        var token = Issue(admin);
        var travelerToken = Issue(traveler);
        var providerToken = Issue(owner);
        Report MakeReport(string origin) => new()
        {
            ReporterId = traveler.UserId, ReportedUserId = owner.UserId, Category = "Test", Origin = origin,
            Details = "private-test-evidence"
        };
        var report = MakeReport("TestApprovedOrigin");
        var privateReport = MakeReport("Unapproved");
        var rollback = MakeReport("TestApprovedOrigin");
        var profile = new ProviderProfile { OwnerUserId = owner.UserId, BusinessName = "Test business", Status = "PendingReview" };
        db.AddRange(report, privateReport, rollback, profile);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        const string root = "/api/v1/admin";
        var route = root + "/reports/" + report.ReportId;
        var review = route + "/start-review";
        var decisions = route + "/decisions";
        var providers = root + "/provider-profiles";
        var audit = root + "/audit-events";
        var reads = new[] { route, root + "/reports", root + "/dashboard/summary", root + "/users", providers, audit };
        void Bearer(string value) => client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", value);
        async Task Status(Task<HttpResponseMessage> operation, HttpStatusCode status, string name)
        {
            using var response = await operation;
            Check(response.StatusCode == status, $"{name} (HTTP {(int)response.StatusCode}, expected {(int)status})");
        }
        foreach (var path in reads) await Status(client.GetAsync(path), HttpStatusCode.Unauthorized, "anonymous " + path);
        foreach (var roleToken in new[] { travelerToken, providerToken })
        {
            Bearer(roleToken);
            foreach (var path in reads) await Status(client.GetAsync(path), HttpStatusCode.Forbidden, "non-admin " + path);
            await Status(client.PostAsJsonAsync(review, new { expectedVersion = report.RowVersion }), HttpStatusCode.Forbidden, "non-admin mutation");
        }

        Bearer(token);
        var swagger = await client.GetStringAsync("/swagger/v1/swagger.json");
        Check(swagger.Contains("/api/v1/admin/reports/{reportId}/decisions"), "review contract in isolated Swagger");
        var summary = await client.GetFromJsonAsync<JsonElement>(root + "/dashboard/summary");
        Check(summary.GetProperty("data").GetProperty("totalUsers").GetInt32() == 3, "real dashboard count");
        var users = await client.GetFromJsonAsync<JsonElement>(root + "/users?role=Traveler&search=Trave&pageSize=1&sort=oldest");
        Check(users.GetProperty("data").GetProperty("totalCount").GetInt32() == 1 && !users.ToString().Contains("@example.invalid"),
            "filtered user page excludes email");
        var page = await client.GetFromJsonAsync<PagedResult<ReportSummary>>(root + "/reports?category=Test&pageSize=1");
        Check(page!.TotalCount == 2 && page.Items.Count == 1, "report queue filters before count and paging");
        await Status(client.GetAsync(root + "/reports/" + privateReport.ReportId), HttpStatusCode.NotFound, "ineligible origin hidden");
        var detail = await client.GetStringAsync(route);
        Check(!detail.Contains("private-test-evidence") && !detail.Contains(traveler.UserId.ToString()), "private details excluded");
        await Status(client.GetAsync(root + "/reports?page=2147483647&pageSize=100"), HttpStatusCode.BadRequest, "overflowing page rejected");
        await Status(client.PostAsJsonAsync(review, new { expectedVersion = "AQ==" }), HttpStatusCode.BadRequest, "short rowversion rejected");
        await Status(client.PostAsJsonAsync(review, new { expectedVersion = "?" }), HttpStatusCode.BadRequest, "malformed Base64 rejected");
        await Status(client.PostAsJsonAsync(review, new { expectedVersion = report.RowVersion, administratorId = traveler.UserId }),
            HttpStatusCode.BadRequest, "actor overposting rejected");
        await Status(client.PostAsJsonAsync(decisions, new { decision = "Resolved", reason = "checked", expectedVersion = report.RowVersion }),
            HttpStatusCode.Conflict, "open report cannot receive terminal decision");
        var competing = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ =>
            client.PostAsJsonAsync(review, new { expectedVersion = report.RowVersion })));
        Check(competing.Count(r => r.StatusCode == HttpStatusCode.OK) == 1 && competing.Count(r => r.StatusCode == HttpStatusCode.Conflict) == 1,
            "simultaneous start-review has one winner and one conflict");
        var started = (await competing.Single(r => r.IsSuccessStatusCode).Content.ReadFromJsonAsync<ReportStartReviewDto>())!;
        foreach (var response in competing) response.Dispose();
        Check(started.Version.Length == 8 && !started.Version.SequenceEqual(report.RowVersion)
            && !await db.ReportDecisions.AnyAsync(), "review advances rowversion without a terminal decision");
        await Status(client.PostAsJsonAsync(decisions, new { decision = "Resolved", reason = "  ", expectedVersion = started.Version }),
            HttpStatusCode.BadRequest, "blank reason rejected");
        await Status(client.PostAsJsonAsync(decisions, new { decision = "Resolved", reason = "checked", expectedVersion = report.RowVersion }),
            HttpStatusCode.Conflict, "stale decision rejected");
        await Status(client.PostAsJsonAsync(decisions, new { decision = "Resolved", reason = "checked", expectedVersion = started.Version }),
            HttpStatusCode.OK, "terminal report decision");
        var saved = await db.ReportDecisions.SingleAsync();
        Check(saved.ReportId == report.ReportId && saved.AdminUserId == admin.UserId && saved.Reason == "checked"
            && (await db.Reports.FindAsync(report.ReportId))!.Status == "Resolved", "committed decision and report match");
        var history = await client.GetFromJsonAsync<AdminAuditPageDto>(audit + "?targetId=" + report.ReportId + "&sortBy=Action");
        Check(history!.TotalCount == 2 && history.Items.All(e => e.ActorUserId == admin.UserId), "immutable server-attributed review history");
        await Status(client.GetAsync(audit + "?action=unknown"), HttpStatusCode.BadRequest, "audit filter allowlist");
        var queue = await client.GetFromJsonAsync<PagedResult<AdminProviderDto>>(providers + "?status=PendingReview&search=business");
        Check(queue!.TotalCount == 1 && queue.Items.Single().ProviderId == profile.ProviderId, "eligible provider queue");
        var providerReview = providers + "/" + profile.ProviderId + "/review";
        var change = new { decision = "ChangesRequested", reason = "reviewed", expectedVersion = profile.RowVersion };
        await Status(client.PostAsJsonAsync(providerReview, change), HttpStatusCode.OK, "provider changes requested");
        await Status(client.PostAsJsonAsync(providerReview, change), HttpStatusCode.Conflict, "duplicate provider review");
        Check(await db.ProviderReviewDecisions.CountAsync() == 1 && await db.AdminAuditEvents.CountAsync(e => e.TargetId == profile.ProviderId) == 1,
            "one provider decision and audit persisted");

        // Force the database to reject the audit only for this case, after the business UPDATE has executed.
        // The constraint lives only in this newly created catalog.
        await db.Database.ExecuteSqlRawAsync("ALTER TABLE dbo.AdminAuditEvents ADD CONSTRAINT CK_Test_FailAudit CHECK (TargetId <> '"
            + rollback.ReportId.ToString("D") + "')");
        await Status(client.PostAsJsonAsync(root + "/reports/" + rollback.ReportId + "/start-review", new { expectedVersion = rollback.RowVersion }),
            HttpStatusCode.InternalServerError, "database audit failure");
        var original = await db.Reports.AsNoTracking().SingleAsync(r => r.ReportId == rollback.ReportId);
        Check(original.Status == "Open" && original.RowVersion.SequenceEqual(rollback.RowVersion)
            && !await db.AdminAuditEvents.AnyAsync(e => e.TargetId == rollback.ReportId), "failed audit rolls back status and version");
        // SQL Server must enforce the one-decision-per-report and actor FK invariants for all writers.
        async Task RejectDecision(ReportDecision invalid, int[] sqlErrors, string name)
        {
            using var writer = app.Services.CreateScope();
            var isolated = writer.ServiceProvider.GetRequiredService<AppDbContext>();
            isolated.ReportDecisions.Add(invalid);
            try
            {
                await isolated.SaveChangesAsync();
                throw new InvalidOperationException("Database accepted an invalid decision.");
            }
            catch (DbUpdateException e) when (e.InnerException is SqlException sql && sqlErrors.Contains(sql.Number))
            {
                Check(true, name);
            }
        }
        await RejectDecision(new ReportDecision
        {
            ReportId = report.ReportId, AdminUserId = admin.UserId, Reason = "duplicate", Decision = "Resolved"
        }, [2601, 2627], "database rejects second terminal decision");
        await RejectDecision(new ReportDecision
        {
            ReportId = rollback.ReportId, AdminUserId = Guid.NewGuid(), Reason = "missing actor", Decision = "Dismissed"
        }, [547], "database enforces decision actor foreign key");
        await db.RefreshSessions.Where(s => s.UserId == admin.UserId).ExecuteUpdateAsync(u => u.SetProperty(s => s.RevokedAt, DateTime.UtcNow));
        await Status(client.GetAsync(route), HttpStatusCode.Unauthorized, "revoked family denied with an otherwise valid JWT");
        await app.StopAsync();
        Console.WriteLine($"{passed} administration checks passed.");
    }
}
