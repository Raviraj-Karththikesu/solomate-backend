using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.DTOs.Administration;
using Solo_Mate_backend.DTOs.Authentication;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Services.Administration;
using Solo_Mate_backend.Services.Authentication;

namespace SoloMate.Administration.Tests;

internal sealed class Release08AccountSuite(Release08Fixture fixture)
{
    private readonly string run = Guid.NewGuid().ToString("N");
    private readonly List<User> accounts = [];
    private User admin = null!;
    private string adminToken = null!;
    private string Reason => "Administration fixture " + run;

    internal static async Task RunAsync()
    {
        using var fixture = new Release08Fixture();
        using var coordinator = await fixture.OpenAsync();
        await Release08Target.LockRunAsync(coordinator.Db);
        await Release08Target.VerifyBaselineAsync(coordinator.Db);
        var suite = new Release08AccountSuite(fixture);
        Console.WriteLine($"Release 08 Administration SQL run {suite.run}");
        try { await suite.ExerciseAsync(); }
        finally
        {
            using var cleanup = await fixture.OpenAsync();
            await suite.CleanupAsync(cleanup.Db);
            await Release08Target.VerifyBaselineAsync(cleanup.Db);
            Console.WriteLine("Run-owned fixtures removed; original Release 08 baseline verified.");
        }
    }

    internal static async Task RunHttpAsync(bool moderation = false)
    {
        var bytes = System.Security.Cryptography.RandomNumberGenerator.GetBytes(64);
        var key = Convert.ToBase64String(bytes);
        Array.Clear(bytes, 0, bytes.Length);

        using var fixture = new Release08Fixture(key);
        using var coordinator = await fixture.OpenAsync();

        await Release08Target.LockRunAsync(coordinator.Db);
        await Release08Target.VerifyBaselineAsync(coordinator.Db);

        using var command = coordinator.Db.Database.GetDbConnection().CreateCommand();
        command.CommandText = "SELECT CONVERT(nvarchar(128), SERVERPROPERTY('ServerName'))";

        var serverName = (string?)await command.ExecuteScalarAsync()
            ?? throw new InvalidOperationException("Missing verified server identity.");

        var suite = new Release08AccountSuite(fixture);

        try
        {
            await suite.ExerciseHttpAsync(key, serverName, moderation);
        }
        finally
        {
            using var cleanup = await fixture.OpenAsync();
            await suite.CleanupAsync(cleanup.Db);
            await Release08Target.VerifyBaselineAsync(cleanup.Db);
            Console.WriteLine("HTTP fixtures removed; empty baseline verified.");
        }
    }

    private async Task ExerciseHttpAsync(string key, string serverName, bool moderation)
    {
        admin = Account("http-admin", UserRole.SystemAdministrator);
        var traveler = Account("http-traveler");
        var provider = Account("http-provider", UserRole.ServiceProvider);

        using (var seed = await fixture.OpenAsync())
        {
            seed.Db.Users.AddRange(accounts);
            await seed.Db.SaveChangesAsync();
        }

        adminToken = (await LoginAsync(admin)).AccessToken;
        var travelerToken = (await LoginAsync(traveler)).AccessToken;
        var providerToken = (await LoginAsync(provider)).AccessToken;

        byte[] version;

        using (var read = await fixture.OpenAsync())
        {
            version = await read.Db.Users
                .Where(u => u.UserId == traveler.UserId)
                .Select(u => u.RowVersion).SingleAsync();
        }

        var listener = new System.Net.Sockets.TcpListener(
            System.Net.IPAddress.Loopback, 0);

        listener.Start();
        var port = ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();

        var url = $"http://127.0.0.1:{port}";

        var repository = Environment.GetEnvironmentVariable(
            "SOLOMATE_ADMIN_HTTP_REPO")
            ?? throw new InvalidOperationException("Repository path required.");

        var dll = Path.Combine(repository, "bin", "Release", "net8.0",
            "Solo_Mate-backend.dll");

        if (!File.Exists(dll))
            throw new FileNotFoundException("Release backend missing.", dll);

        var start = new System.Diagnostics.ProcessStartInfo("dotnet")
        {
            UseShellExecute = false,
            WorkingDirectory = repository
        };

        start.ArgumentList.Add(dll);
        start.ArgumentList.Add("--urls");
        start.ArgumentList.Add(url);

        start.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
        start.Environment["DOTNET_ENVIRONMENT"] = "Development";

        start.Environment["Jwt__Enabled"] = "true";
        start.Environment["Jwt__Issuer"] = "admin-test";
        start.Environment["Jwt__Audience"] = "admin-test-api";
        start.Environment["Jwt__SigningKey"] = key;

        start.Environment["Administration__Enabled"] = "true";
        start.Environment["Administration__RestorationProvenanceApproved"] = "false";

        if (moderation)
        {
            foreach (var name in start.Environment.Keys.Where(k =>
                k.StartsWith("Administration__ApprovedReportOrigins",
                    StringComparison.OrdinalIgnoreCase)).ToArray())
                start.Environment.Remove(name);

            start.Environment["Administration__ApprovedReportOrigins__0"] =
                "TestApprovedOrigin";
        }

        start.Environment["Administration__ApprovedDatabase__DataSource"] =
            @"(localdb)\MSSQLLocalDB";

        start.Environment["Administration__ApprovedDatabase__ServerName"] =
            serverName;

        start.Environment["Administration__ApprovedDatabase__DatabaseName"] =
            "SoloMate_J26_Administration_Release08";

        start.Environment["Administration__ApprovedDatabase__DatabaseGuid"] =
            "F6AEC01E-12D3-470E-8D49-4D2B3D38B333";

        start.Environment["ConnectionStrings__SoloMate"] =
            Release08Target.ConnectionString;

        start.Environment["Logging__LogLevel__Default"] = "Warning";

        using var host = System.Diagnostics.Process.Start(start)
            ?? throw new InvalidOperationException("Backend startup failed.");

        try
        {
            using var client = new HttpClient
            {
                BaseAddress = new Uri(url),
                Timeout = TimeSpan.FromSeconds(15)
            };

            var ready = false;

            for (var i = 0; i < 30; i++)
            {
                if (host.HasExited)
                    throw new InvalidOperationException("Backend exited during startup.");

                try
                {
                    using var timeout = new CancellationTokenSource(
                        TimeSpan.FromSeconds(2));

                    using var response = await client.GetAsync(
                        "/swagger/v1/swagger.json", timeout.Token);

                    if (response.IsSuccessStatusCode)
                    {
                        ready = true;
                        break;
                    }
                }
                catch (HttpRequestException) { }
                catch (OperationCanceledException) { }

                await Task.Delay(500);
            }

            Program.Check(ready, "real Administration backend ready");

            if (moderation)
            {
                await ExerciseModerationHttpAsync(
                    client, traveler, provider,
                    travelerToken, providerToken);
                return;
            }

            const string root = "/api/v1/admin";

            async Task Call(
                HttpMethod method, string path, string token,
                int expected, string name, object? body = null)
            {
                using var request = new HttpRequestMessage(method, path);

                request.Headers.Authorization =
                    new System.Net.Http.Headers.AuthenticationHeaderValue(
                        "Bearer", token);

                if (body != null)
                    request.Content =
                        System.Net.Http.Json.JsonContent.Create(body);

                using var response = await client.SendAsync(request);

                Program.Check(
                    (int)response.StatusCode == expected,
                    $"{name}: expected {expected}, actual {(int)response.StatusCode}");
            }

            var userPath = $"{root}/users/{traveler.UserId}";
            var statusPath = userPath + "/status";

            object Mutation(
                byte[] expectedVersion,
                string status = "Restricted") =>
                new UserStatusRequest
                {
                    TargetStatus = status,
                    Reason = Reason,
                    ExpectedVersion = expectedVersion
                };

            await Call(HttpMethod.Get, root + "/users",
                adminToken, 200, "administrator users list");

            await Call(HttpMethod.Get, userPath,
                adminToken, 200, "administrator user details");

            await Call(HttpMethod.Get, root + "/dashboard/summary",
                adminToken, 200, "administrator dashboard");

            await Call(HttpMethod.Get, root + "/audit-events",
                adminToken, 200, "administrator audit history");

            await Call(HttpMethod.Get, root + "/users",
                travelerToken, 403, "traveler access denied");

            await Call(HttpMethod.Get, root + "/users",
                providerToken, 403, "provider access denied");

            await Call(HttpMethod.Get, root + "/users",
                "invalid-token", 401, "invalid bearer rejected");

            await Call(HttpMethod.Patch, statusPath,
                travelerToken, 403, "traveler mutation denied",
                Mutation(version));

            await Call(HttpMethod.Patch, statusPath,
                providerToken, 403, "provider mutation denied",
                Mutation(version));

            var stale = version.ToArray();
            stale[0] ^= 1;

            await Call(HttpMethod.Patch, statusPath,
                adminToken, 409, "stale rowversion rejected",
                Mutation(stale));

            await Call(HttpMethod.Patch, statusPath,
                adminToken, 200, "authenticated traveler suspension",
                Mutation(version));

            byte[] suspendedVersion;

            using (var read = await fixture.OpenAsync())
            {
                var stored = await read.Db.Users.AsNoTracking()
                    .SingleAsync(u => u.UserId == traveler.UserId);

                suspendedVersion = stored.RowVersion;

                Program.Check(
                    !stored.IsActive && stored.IsEmailVerified,
                    "HTTP suspension persisted correctly");

                Program.Check(
                    await read.Db.AccountRestrictions.CountAsync(
                        r => r.UserId == traveler.UserId &&
                             r.EndedAt == null) == 1,
                    "HTTP suspension restriction persisted");

                Program.Check(
                    await read.Db.AdminAuditEvents.CountAsync(
                        e => e.TargetId == traveler.UserId &&
                             e.Action == "UserSuspended") == 1,
                    "HTTP suspension audit persisted");

                var sessions = await read.Db.RefreshSessions
                    .Where(s => s.UserId == traveler.UserId)
                    .ToListAsync();

                Program.Check(
                    sessions.Count > 0 &&
                    sessions.All(s => s.RevokedAt.HasValue),
                    "HTTP suspension revoked traveler refresh sessions");
            }

            await Call(HttpMethod.Get, root + "/users",
                travelerToken, 401, "suspended bearer rejected");

            await Call(HttpMethod.Patch, statusPath,
                adminToken, 409, "duplicate suspension rejected",
                Mutation(suspendedVersion));

            await Call(HttpMethod.Patch, statusPath,
                adminToken, 503, "unapproved reactivation remains disabled",
                Mutation(suspendedVersion, "Active"));

            await Call(HttpMethod.Get, root + "/users",
                adminToken, 200, "administrator bearer remains eligible");
        }
        finally
        {
            if (!host.HasExited)
            {
                host.Kill(entireProcessTree: true);
                await host.WaitForExitAsync();
            }

            Console.WriteLine("Controlled HTTP backend stopped.");
        }
    }

    private readonly List<Report> moderationReports = [];
    private readonly List<ProviderProfile> moderationProviders = [];

    private async Task ExerciseModerationHttpAsync(
        HttpClient client, User traveler, User provider,
        string travelerToken, string providerToken)
    {
        var secondOwner = Account("review-provider", UserRole.ServiceProvider);

        Report MakeReport(string origin)
        {
            var now = DateTimeOffset.UtcNow;
            var report = new Report
            {
                ReporterId = traveler.UserId,
                ReportedUserId = provider.UserId,
                Category = "Test",
                Origin = origin,
                Details = Reason + " confidential evidence",
                Status = "Open",
                CreatedAt = now,
                UpdatedAtUtc = now
            };

            moderationReports.Add(report);
            return report;
        }

        ProviderProfile MakeProvider(User owner, string label)
        {
            var now = DateTimeOffset.UtcNow;
            var profile = new ProviderProfile
            {
                OwnerUserId = owner.UserId,
                BusinessName = Reason + " " + label,
                Status = "PendingReview",
                SubmittedAt = now,
                UpdatedAt = now
            };

            moderationProviders.Add(profile);
            return profile;
        }

        var resolved = MakeReport("TestApprovedOrigin");
        var dismissed = MakeReport("TestApprovedOrigin");
        var rollback = MakeReport("TestApprovedOrigin");
        var hidden = MakeReport("Unapproved");

        var changes = MakeProvider(provider, "changes");
        var rejected = MakeProvider(secondOwner, "rejected");

        using (var seed = await fixture.OpenAsync())
        {
            seed.Db.Users.Add(secondOwner);
            seed.Db.Reports.AddRange(moderationReports);
            seed.Db.ProviderProfiles.AddRange(moderationProviders);
            await seed.Db.SaveChangesAsync();
        }

        const string root = "/api/v1/admin";

        var jsonOptions = new System.Text.Json.JsonSerializerOptions(
            System.Text.Json.JsonSerializerDefaults.Web);

        async Task<string> Send(
            HttpMethod method, string path, int expected,
            string name, object? body = null, string? bearer = null)
        {
            using var request = new HttpRequestMessage(method, path);

            var token = bearer ?? adminToken;
            if (token.Length != 0)
                request.Headers.Authorization =
                    new System.Net.Http.Headers.AuthenticationHeaderValue(
                        "Bearer", token);

            if (body != null)
                request.Content =
                    System.Net.Http.Json.JsonContent.Create(body);

            using var response = await client.SendAsync(request);

            Program.Check((int)response.StatusCode == expected,
                $"{name}: expected {expected}, actual {(int)response.StatusCode}");

            return await response.Content.ReadAsStringAsync();
        }

        T Parse<T>(string body) where T : class =>
            System.Text.Json.JsonSerializer.Deserialize<T>(body, jsonOptions)
            ?? throw new InvalidOperationException("Missing HTTP response.");

        string ReportPath(Report r) => root + "/reports/" + r.ReportId;

        string ProviderPath(ProviderProfile p) =>
            root + "/provider-profiles/" + p.ProviderId;

        object Review(byte[] version) => new { expectedVersion = version };

        object Decision(string decision, byte[] version) =>
            new { decision, reason = Reason, expectedVersion = version };

        // Authorization
        await Send(HttpMethod.Get, root + "/reports", 401,
            "anonymous report access", bearer: "");

        await Send(HttpMethod.Get, root + "/provider-profiles", 401,
            "anonymous provider access", bearer: "");

        foreach (var token in new[] { travelerToken, providerToken })
        {
            await Send(HttpMethod.Get, root + "/reports", 403,
                "non-admin report access denied", bearer: token);

            await Send(HttpMethod.Get, root + "/provider-profiles", 403,
                "non-admin provider access denied", bearer: token);

            await Send(HttpMethod.Post,
                ReportPath(resolved) + "/start-review", 403,
                "non-admin report mutation denied",
                Review(resolved.RowVersion), token);

            await Send(HttpMethod.Post,
                ProviderPath(changes) + "/review", 403,
                "non-admin provider mutation denied",
                Decision("Rejected", changes.RowVersion), token);
        }

        // Report visibility and pagination
        var reports = Parse<PagedResult<ReportSummary>>(await Send(
            HttpMethod.Get, root + "/reports?category=Test&pageSize=1",
            200, "report queue"));

        Program.Check(reports.TotalCount == 3 && reports.Items.Count == 1,
            "origin filtering occurs before pagination");

        await Send(HttpMethod.Get, ReportPath(hidden), 404,
            "unapproved report origin hidden");

        await Send(HttpMethod.Post, ReportPath(hidden) + "/start-review",
            404, "unapproved report mutation denied",
            Review(hidden.RowVersion));

        var detailJson = await Send(HttpMethod.Get, ReportPath(resolved),
            200, "authorized report detail");

        var detail = Parse<AuthorizedReportDto>(detailJson);

        Program.Check(
            detail.ReportId == resolved.ReportId &&
            detail.Version.Length == 8 &&
            !detailJson.Contains("confidential evidence") &&
            !detailJson.Contains(traveler.UserId.ToString()),
            "private report details excluded");

        await Send(HttpMethod.Get,
            root + "/reports?page=2147483647&pageSize=100",
            400, "overflowing report pagination rejected");

        await Send(HttpMethod.Post,
            ReportPath(resolved) + "/start-review",
            400, "short rowversion rejected",
            new { expectedVersion = "AQ==" });

        await Send(HttpMethod.Post,
            ReportPath(resolved) + "/start-review",
            400, "malformed Base64 rejected",
            new { expectedVersion = "?" });

        await Send(HttpMethod.Post,
            ReportPath(resolved) + "/start-review",
            400, "overposted administrator rejected",
            new { expectedVersion = resolved.RowVersion,
                administratorId = traveler.UserId });

        await Send(HttpMethod.Post,
            ReportPath(resolved) + "/decisions",
            409, "terminal decision before review rejected",
            Decision("Resolved", resolved.RowVersion));

        // Concurrent reviewers
        async Task<int> StartCompetingAsync()
        {
            using var request = new HttpRequestMessage(
                HttpMethod.Post, ReportPath(resolved) + "/start-review");

            request.Headers.Authorization =
                new System.Net.Http.Headers.AuthenticationHeaderValue(
                    "Bearer", adminToken);

            request.Content = System.Net.Http.Json.JsonContent.Create(
                Review(resolved.RowVersion));

            using var response = await client.SendAsync(request);
            return (int)response.StatusCode;
        }

        var competing = await Task.WhenAll(
            StartCompetingAsync(), StartCompetingAsync());

        Program.Check(
            competing.Count(x => x == 200) == 1 &&
            competing.Count(x => x == 409) == 1,
            "concurrent start-review allows one winner");

        var reviewing = Parse<AuthorizedReportDto>(await Send(
            HttpMethod.Get, ReportPath(resolved),
            200, "reviewed report details"));

        Program.Check(
            reviewing.CaseStatus == "Reviewing" &&
            !reviewing.Version.SequenceEqual(resolved.RowVersion),
            "review advances report rowversion");

        await Send(HttpMethod.Post, ReportPath(resolved) + "/decisions",
            409, "stale report decision rejected",
            Decision("Resolved", resolved.RowVersion));

        await Send(HttpMethod.Post, ReportPath(resolved) + "/decisions",
            400, "blank decision reason rejected",
            new { decision = "Resolved", reason = " ",
                expectedVersion = reviewing.Version });

        var terminal = Parse<DecisionDto>(await Send(
            HttpMethod.Post, ReportPath(resolved) + "/decisions",
            200, "resolve report",
            Decision("Resolved", reviewing.Version)));

        await Send(HttpMethod.Post, ReportPath(resolved) + "/decisions",
            409, "duplicate terminal report decision rejected",
            Decision("Resolved", terminal.Version));

        var started = Parse<ReportStartReviewDto>(await Send(
            HttpMethod.Post, ReportPath(dismissed) + "/start-review",
            200, "start dismissal review",
            Review(dismissed.RowVersion)));

        await Send(HttpMethod.Post, ReportPath(dismissed) + "/decisions",
            200, "dismiss report",
            Decision("Dismissed", started.Version));

        // Transaction rollback with a test-only interceptor
        using (var fault = await fixture.OpenAsync())
        {
            fault.Probe.RejectModerationAuditFor = rollback.ReportId;

            var repository = new Solo_Mate_backend.Repositories.AdminReportRepository(
                fault.Db, new AdminReportScope(["TestApprovedOrigin"]));

            try
            {
                await repository.StartReviewAsync(admin.UserId,
                    rollback.ReportId,
                    new ReportStartReviewRequest
                    {
                        ExpectedVersion = rollback.RowVersion
                    });

                throw new InvalidOperationException(
                    "Expected report audit failure.");
            }
            catch (Release08AuditFault) { }
        }

        using (var read = await fixture.OpenAsync())
        {
            var stored = await read.Db.Reports.AsNoTracking()
                .SingleAsync(r => r.ReportId == rollback.ReportId);

            Program.Check(stored.Status == "Open" &&
                stored.RowVersion.SequenceEqual(rollback.RowVersion) &&
                !await read.Db.AdminAuditEvents.AnyAsync(
                    e => e.TargetId == rollback.ReportId),
                "report audit failure rolls back status and version");
        }

        var history = Parse<AdminAuditPageDto>(await Send(
            HttpMethod.Get,
            root + "/audit-events?targetId=" + resolved.ReportId,
            200, "report audit history"));

        Program.Check(history.TotalCount == 2 &&
            history.Items.All(e => e.ActorUserId == admin.UserId),
            "report history has server-attributed actor");

        await Send(HttpMethod.Get, root + "/audit-events?action=unknown",
            400, "unknown audit filter rejected");

        // Provider review
        var providers = Parse<PagedResult<AdminProviderDto>>(await Send(
            HttpMethod.Get,
            root + "/provider-profiles?status=PendingReview&search=" + run,
            200, "provider review queue"));

        Program.Check(providers.TotalCount == 2,
            "eligible provider records returned");

        var providerDetail = Parse<AdminProviderDto>(await Send(
            HttpMethod.Get, ProviderPath(changes),
            200, "provider detail"));

        Program.Check(providerDetail.ProviderId == changes.ProviderId &&
            providerDetail.Version.Length == 8,
            "provider detail includes concurrency version");

        await Send(HttpMethod.Post, ProviderPath(changes) + "/review",
            400, "unapproved provider approval denied",
            Decision("Approved", changes.RowVersion));

        var stale = changes.RowVersion.ToArray();
        stale[0] ^= 1;

        await Send(HttpMethod.Post, ProviderPath(changes) + "/review",
            409, "stale provider review rejected",
            Decision("ChangesRequested", stale));

        var changed = Parse<AdminProviderDto>(await Send(
            HttpMethod.Post, ProviderPath(changes) + "/review",
            200, "provider changes requested",
            Decision("ChangesRequested", changes.RowVersion)));

        Program.Check(changed.Status == "ChangesRequested" &&
            !changed.Version.SequenceEqual(changes.RowVersion),
            "provider review advances state and rowversion");

        await Send(HttpMethod.Post, ProviderPath(changes) + "/review",
            409, "duplicate provider review rejected",
            Decision("Rejected", changed.Version));

        using (var fault = await fixture.OpenAsync())
        {
            fault.Probe.RejectModerationAuditFor = rejected.ProviderId;

            var repository =
                new Solo_Mate_backend.Repositories.AdminProviderRepository(fault.Db);

            try
            {
                await repository.ReviewAsync(admin.UserId,
                    rejected.ProviderId,
                    new AdminProviderReviewRequest
                    {
                        Decision = "Rejected",
                        Reason = Reason,
                        ExpectedVersion = rejected.RowVersion
                    }, default);

                throw new InvalidOperationException(
                    "Expected provider audit failure.");
            }
            catch (Release08AuditFault) { }
        }

        using (var read = await fixture.OpenAsync())
        {
            var stored = await read.Db.ProviderProfiles.AsNoTracking()
                .SingleAsync(p => p.ProviderId == rejected.ProviderId);

            Program.Check(stored.Status == "PendingReview" &&
                stored.RowVersion.SequenceEqual(rejected.RowVersion) &&
                !await read.Db.ProviderReviewDecisions.AnyAsync(
                    d => d.ProviderId == rejected.ProviderId) &&
                !await read.Db.AdminAuditEvents.AnyAsync(
                    e => e.TargetId == rejected.ProviderId),
                "provider audit failure rolls back all writes");
        }

        await Send(HttpMethod.Post, ProviderPath(rejected) + "/review",
            200, "provider rejection",
            Decision("Rejected", rejected.RowVersion));

        // Verify committed SQL state.
        using (var read = await fixture.OpenAsync())
        {
            foreach (var item in new[]
            {
                (Report: resolved, Status: "Resolved"),
                (Report: dismissed, Status: "Dismissed")
            })
            {
                var stored = await read.Db.Reports.AsNoTracking()
                    .SingleAsync(r => r.ReportId == item.Report.ReportId);

                var decision = await read.Db.ReportDecisions
                    .SingleAsync(d => d.ReportId == item.Report.ReportId);

                Program.Check(stored.Status == item.Status &&
                    decision.Decision == item.Status &&
                    decision.AdminUserId == admin.UserId &&
                    decision.Reason == Reason,
                    "persisted report decision: " + item.Status);
            }

            foreach (var item in new[]
            {
                (Profile: changes, Status: "ChangesRequested"),
                (Profile: rejected, Status: "Rejected")
            })
            {
                var stored = await read.Db.ProviderProfiles.AsNoTracking()
                    .SingleAsync(p => p.ProviderId == item.Profile.ProviderId);

                var decision = await read.Db.ProviderReviewDecisions
                    .SingleAsync(d => d.ProviderId == item.Profile.ProviderId);

                Program.Check(stored.Status == item.Status &&
                    decision.Decision == item.Status &&
                    decision.AdminUserId == admin.UserId &&
                    decision.ExpectedVersion.SequenceEqual(item.Profile.RowVersion) &&
                    await read.Db.AdminAuditEvents.CountAsync(
                        e => e.TargetId == item.Profile.ProviderId &&
                             e.ActorUserId == admin.UserId &&
                             e.Action == "Provider" + item.Status) == 1,
                    "persisted provider decision and audit: " + item.Status);
            }
        }
    }

    private async Task CleanupModerationAsync(AppDbContext db)
    {
        var reportIds = moderationReports.Select(r => r.ReportId).ToArray();
        var providerIds = moderationProviders.Select(p => p.ProviderId).ToArray();

        if (reportIds.Length == 0 && providerIds.Length == 0)
            return;

        var reports = await db.Reports.AsNoTracking()
            .Where(r => reportIds.Contains(r.ReportId)).ToListAsync();

        var providers = await db.ProviderProfiles.AsNoTracking()
            .Where(p => providerIds.Contains(p.ProviderId)).ToListAsync();

        if (reports.Any(r => !moderationReports.Any(expected =>
                expected.ReportId == r.ReportId &&
                expected.ReporterId == r.ReporterId &&
                expected.ReportedUserId == r.ReportedUserId &&
                expected.Details == r.Details)) ||
            providers.Any(p => !moderationProviders.Any(expected =>
                expected.ProviderId == p.ProviderId &&
                expected.OwnerUserId == p.OwnerUserId &&
                expected.BusinessName == p.BusinessName)))
            throw new InvalidOperationException(
                "Unexpected moderation fixture ownership.");

        var targets = reportIds.Concat(providerIds).ToArray();

        await db.AdminAuditEvents.Where(e =>
            e.ActorUserId == admin.UserId && e.TargetId.HasValue &&
            targets.Contains(e.TargetId.Value)).ExecuteDeleteAsync();

        await db.ReportDecisions.Where(d =>
            reportIds.Contains(d.ReportId) &&
            d.AdminUserId == admin.UserId).ExecuteDeleteAsync();

        await db.ProviderReviewDecisions.Where(d =>
            providerIds.Contains(d.ProviderId) &&
            d.AdminUserId == admin.UserId).ExecuteDeleteAsync();

        await db.Reports.Where(r =>
            reportIds.Contains(r.ReportId)).ExecuteDeleteAsync();

        await db.ProviderProfiles.Where(p =>
            providerIds.Contains(p.ProviderId)).ExecuteDeleteAsync();
    }

    private User Account(string label, UserRole role = UserRole.Traveler, bool active = true)
    {
        var user = new User { Email = $"{label}-{run}@example.invalid", FullName = Reason, Role = role,
            IsActive = active, IsEmailVerified = true, PasswordHash = fixture.PasswordHash };
        accounts.Add(user);
        return user;
    }

    private async Task ExerciseAsync()
    {
        admin = Account("actor", UserRole.SystemAdministrator);
        var peer = Account("peer", UserRole.SystemAdministrator);
        var provider = Account("provider", UserRole.ServiceProvider);
        var traveler = Account("traveler");
        var unrelated = Account("disabled", active: false);
        var rollback = Account("rollback");
        var competing = Account("competing");
        var loginRace = Account("login");
        var refreshRace = Account("refresh");
        var prior = new AccountRestriction
        {
            UserId = traveler.UserId, AdminUserId = admin.UserId, Reason = Reason, CreatedAt = DateTimeOffset.UtcNow.AddDays(-2),
            EndedAt = DateTimeOffset.UtcNow.AddDays(-1), EndedByAdminUserId = admin.UserId, EndReason = Reason
        };
        using (var seed = await fixture.OpenAsync())
        {
            seed.Db.Users.AddRange(accounts);
            seed.Db.AccountRestrictions.Add(prior);
            await seed.Db.SaveChangesAsync();
        }
        adminToken = (await LoginAsync(admin)).AccessToken;
        var first = await LoginAsync(traveler);
        var second = await LoginAsync(traveler);
        foreach (var target in new[] { admin, peer, provider })
        {
            await ExpectAdminAsync(() => ChangeAsync(target), AdminFailure.Forbidden);
            await ExpectAdminAsync(() => ChangeAsync(target, status: "Active"), AdminFailure.Forbidden);
        }
        await ExpectAdminAsync(() => ChangeAsync(traveler, bearer: first.AccessToken), AdminFailure.Forbidden);
        await ExpectAdminAsync(() => ChangeAsync(unrelated, status: "Active"), AdminFailure.Conflict);
        await ExpectAdminAsync(() => ChangeAsync(traveler, traveler.RowVersion), AdminFailure.Conflict);
        Program.Check(true, "protected targets, traveler actor, unrelated disablement and stale version rejected");

        var result = await ChangeAsync(traveler);
        await ExpectAdminAsync(() => ChangeAsync(traveler, result.Version), AdminFailure.Conflict);
        await ExpectAdminAsync(() => ChangeAsync(traveler, result.Version, "Active"), AdminFailure.Unavailable);
        using (var read = await fixture.OpenAsync())
        {
            var target = await read.Db.Users.AsNoTracking().SingleAsync(u => u.UserId == traveler.UserId);
            var history = await read.Db.AccountRestrictions.Where(r => r.UserId == target.UserId).ToListAsync();
            var closed = history.Single(r => r.EndedAt != null);
            var open = history.Single(r => r.EndedAt == null);
            var audit = await read.Db.AdminAuditEvents.SingleAsync(e => e.TargetId == target.UserId);
            Program.Check(!target.IsActive && target.IsEmailVerified && !result.IsActive && result.Version.SequenceEqual(target.RowVersion),
                "returned suspension matches stored availability and version");
            Program.Check(history.Count == 2 && closed.RestrictionId == prior.RestrictionId && closed.RowVersion.SequenceEqual(prior.RowVersion)
                && open.AdminUserId == admin.UserId && open.Reason == Reason, "one new restriction and original closed history preserved");
            var expectedCorrelation = $"{open.RestrictionId:N}:{Convert.ToHexString(target.RowVersion)}:{Convert.ToHexString(open.RowVersion)}";
            Program.Check(audit.Action == "UserSuspended" && audit.TargetType == "User" && audit.ActorUserId == admin.UserId
                && audit.CreatedAt == open.CreatedAt && audit.CorrelationId == expectedCorrelation, "single correctly correlated audit");
            var sessions = await read.Db.RefreshSessions.Where(s => s.UserId == target.UserId).ToArrayAsync();
            Program.Check(sessions.Length == 2 && sessions.Select(s => s.TokenFamilyId).Distinct().Count() == 2
                && sessions.All(s => s.RevokedAt == open.CreatedAt.UtcDateTime), "both login families revoked at suspension");
            var protectedIds = new[] { admin.UserId, peer.UserId, provider.UserId, unrelated.UserId };
            Program.Check(!await read.Db.AccountRestrictions.AnyAsync(r => protectedIds.Contains(r.UserId)) &&
                !await read.Db.AdminAuditEvents.AnyAsync(e => e.TargetId.HasValue && protectedIds.Contains(e.TargetId.Value)),
                "denied mutations leave protected targets without restriction or audit");
        }
        await AssertBearerAsync(first.AccessToken, false);
        await AssertBearerAsync(second.AccessToken, false);
        await AssertBearerAsync(adminToken, true);
        await ExpectAuthAsync(() => LoginAsync(traveler), AuthErrorCode.InvalidCredentials);
        using (var rejected = await fixture.OpenAsync())
            await ExpectAuthAsync(() => rejected.RefreshAsync(first.RefreshToken), AuthErrorCode.InvalidToken);

        await TestRollbackAsync(rollback);
        await TestCompetingSuspensionsAsync(competing);
        await TestIssuanceRaceAsync(loginRace, refresh: false);
        await TestIssuanceRaceAsync(refreshRace, refresh: true);
    }

    private async Task<AuthResponseDto> LoginAsync(User user)
    {
        using var request = await fixture.OpenAsync();
        return await request.LoginAsync(user, fixture.Password);
    }

    private async Task AssertBearerAsync(string token, bool eligible)
    {
        using var request = await fixture.OpenAsync();
        Program.Check(await request.BearerAsync(token) == eligible, "centralized bearer eligibility matches persisted state");
    }

    private async Task<UserAdminDto> ChangeAsync(User user, byte[]? version = null, string status = "Restricted", string? bearer = null)
    {
        using var request = await fixture.OpenAsync();
        version ??= await request.Db.Users.Where(u => u.UserId == user.UserId).Select(u => u.RowVersion).SingleAsync();
        return await request.ChangeAsync(bearer ?? adminToken, user.UserId, version, status, Reason);
    }

    private async Task TestRollbackAsync(User user)
    {
        var login = await LoginAsync(user);
        using var failing = await fixture.OpenAsync();
        var id = user.UserId;
        var version = await failing.Db.Users.Where(u => u.UserId == id).Select(u => u.RowVersion).SingleAsync();
        var before = await failing.Db.RefreshSessions.AsNoTracking().SingleAsync(s => s.UserId == id);
        failing.Probe.RejectAuditFor = id;
        try
        {
            await failing.ChangeAsync(adminToken, id, version, "Restricted", Reason);
            throw new InvalidOperationException("Expected staged audit failure.");
        }
        catch (Release08AuditFault) { }
        using var read = await fixture.OpenAsync();
        var after = await read.Db.Users.SingleAsync(u => u.UserId == id);
        var session = await read.Db.RefreshSessions.SingleAsync(s => s.UserId == id);
        Program.Check(after.IsActive && after.RowVersion.SequenceEqual(version) && session.RevokedAt == null &&
            session.RowVersion.SequenceEqual(before.RowVersion) && !await read.Db.AccountRestrictions.AnyAsync(r => r.UserId == id) &&
            !await read.Db.AdminAuditEvents.AnyAsync(e => e.TargetId == id), "audit failure rolls back all four writes");
        await AssertBearerAsync(login.AccessToken, true);
    }

    private async Task TestIssuanceRaceAsync(User user, bool refresh)
    {
        var original = await LoginAsync(user);
        using var paused = await fixture.OpenAsync();
        paused.Probe.PauseAuthenticationSave = true;
        var issuance = refresh ? paused.RefreshAsync(original.RefreshToken) : paused.LoginAsync(user, fixture.Password);
        // Observe the losing request after its reads. Commit suspension on a different connection before releasing its save.
        try
        {
            var reached = await Task.WhenAny(paused.Probe.Ready.Task, issuance).WaitAsync(TimeSpan.FromSeconds(30));
            if (reached != paused.Probe.Ready.Task) throw new InvalidOperationException("Authentication did not reach the save barrier.");
            await ChangeAsync(user);
        }
        finally
        {
            paused.Probe.Release.TrySetResult();
            // Drain the bounded SQL operation before disposing the scope or starting cleanup.
            await Task.WhenAny(issuance);
        }
        await ExpectAuthAsync(() => issuance, refresh ? AuthErrorCode.InvalidToken : AuthErrorCode.ConcurrencyConflict);
        using var read = await fixture.OpenAsync();
        var sessions = await read.Db.RefreshSessions.Where(s => s.UserId == user.UserId).ToListAsync();
        Program.Check(sessions.Count == 1 && sessions[0].RevokedAt.HasValue && sessions[0].ReplacedBySessionId == null &&
            !await read.Db.Users.AnyAsync(u => u.UserId == user.UserId && u.IsActive) &&
            await read.Db.AccountRestrictions.CountAsync(r => r.UserId == user.UserId && r.EndedAt == null) == 1 &&
            await read.Db.AdminAuditEvents.CountAsync(e => e.TargetId == user.UserId && e.Action == "UserSuspended") == 1,
            refresh ? "racing refresh cannot commit a successor" : "racing login cannot commit another family");
        await AssertBearerAsync(original.AccessToken, false);
    }

    private async Task TestCompetingSuspensionsAsync(User user)
    {
        async Task<bool> Attempt()
        {
            try { await ChangeAsync(user, user.RowVersion); return true; }
            catch (AdminRequestException e) when (e.Failure == AdminFailure.Conflict) { return false; }
        }
        var results = await Task.WhenAll(Attempt(), Attempt());
        using var read = await fixture.OpenAsync();
        Program.Check(results.Count(success => success) == 1 &&
            await read.Db.AccountRestrictions.CountAsync(r => r.UserId == user.UserId && r.EndedAt == null) == 1 &&
            await read.Db.AdminAuditEvents.CountAsync(e => e.TargetId == user.UserId && e.Action == "UserSuspended") == 1,
            "same-version contenders commit exactly one restriction and audit");
    }

    private static async Task ExpectAdminAsync(Func<Task> operation, AdminFailure failure)
    {
        try { await operation(); }
        catch (AdminRequestException e) when (e.Failure == failure) { return; }
        throw new InvalidOperationException($"Expected administration failure {failure}.");
    }

    private static async Task ExpectAuthAsync(Func<Task> operation, AuthErrorCode error)
    {
        try { await operation(); }
        catch (AuthServiceException e) when (e.ErrorCode == error) { return; }
        throw new InvalidOperationException($"Expected authentication failure {error}.");
    }

    private async Task CleanupAsync(AppDbContext db)
    {
        var ids = accounts.Select(u => u.UserId).ToArray();
        if (ids.Length == 0) return;
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        var owned = await db.Users.Where(u => ids.Contains(u.UserId)).Select(u => new { u.UserId, u.Email }).ToListAsync();
        if (owned.Any(row => !accounts.Any(u => u.UserId == row.UserId && u.Email == row.Email)))
            throw new InvalidOperationException("Unexpected fixture ownership. Cleanup stopped.");
        await CleanupModerationAsync(db);
        await db.AdminAuditEvents.Where(e => ids.Contains(e.ActorUserId) && e.TargetType == "User"
            && e.TargetId.HasValue && ids.Contains(e.TargetId.Value)).ExecuteDeleteAsync();
        await db.AccountRestrictions.Where(r => ids.Contains(r.UserId) && ids.Contains(r.AdminUserId)).ExecuteDeleteAsync();
        await db.AuthAuditEvents.Where(e => e.UserId.HasValue && ids.Contains(e.UserId.Value)).ExecuteDeleteAsync();
        await db.RefreshSessions.Where(s => ids.Contains(s.UserId)).ExecuteDeleteAsync();
        await db.Users.Where(u => ids.Contains(u.UserId)).ExecuteDeleteAsync();
        await tx.CommitAsync();
    }
}
