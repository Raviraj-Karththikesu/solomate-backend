using System.Diagnostics;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.DTOs.ConnectMe;
using Solo_Mate_backend.Interfaces.Services.Authentication;
using Solo_Mate_backend.Repositories.ConnectMe.Transactions;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using Solo_Mate_backend.Controllers.ConnectMe;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.Interfaces.Services.ConnectMe;
using Solo_Mate_backend.Services.Authentication;
using Solo_Mate_backend.Services.ConnectMe;

const string database =
    "SoloMate_Prasanna_ConnectMe_Release08";

const string connectionString =
    @"Server=(localdb)\MSSQLLocalDB;Database=" +
    database +
    ";Integrated Security=True;TrustServerCertificate=True";

const string issuer = "SoloMate.ConnectMe.IsolatedTests";
const string audience = "SoloMate.ConnectMe.Tests";

string signingKey =
    Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));

string cursorKey =
    Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

Environment.SetEnvironmentVariable(
    "Jwt__SigningKey", signingKey);

var builder = WebApplication.CreateBuilder(
    new WebApplicationOptions
    {
        EnvironmentName = "Development",
        Args = Array.Empty<string>()
    });

builder.Configuration.AddInMemoryCollection(
    new Dictionary<string, string?>
    {
        ["Jwt:Enabled"] = "true",
        ["Jwt:Issuer"] = issuer,
        ["Jwt:Audience"] = audience,
        ["ConnectMe:CursorSigningKey"] = cursorKey
    });

builder.Configuration.AddEnvironmentVariables();

builder.Configuration.AddInMemoryCollection(
    new Dictionary<string, string?>
    {
        ["Jwt:Enabled"] = "true",
        ["Jwt:Issuer"] = issuer,
        ["Jwt:Audience"] = audience,
        ["ConnectMe:CursorSigningKey"] = cursorKey
    });

builder.Logging.ClearProviders();

builder.WebHost.UseUrls("http://127.0.0.1:0");

builder.Services.AddDbContext<AppDbContext>(
    options => options.UseSqlServer(connectionString));

builder.Services.AddJwtSecurityFoundation(
    builder.Configuration);

builder.Services.AddAuthorization();
builder.Services.AddSignalR();

builder.Services
    .AddControllers()
    .AddApplicationPart(
        typeof(ConnectMeController).Assembly)
    .AddConnectMeControllers();

builder.Services.AddConnectMeModule(
    builder.Configuration,
    builder.Environment);

builder.Services.AddEndpointsApiExplorer();

builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Connect Me Isolated API",
        Version = "v1"
    });

    options.AddSecurityDefinition(
        "ConnectMeBearer",
        new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT"
        });

    options.OperationFilter<
        ConnectMeSwaggerOperationFilter>();
});

await using var app = builder.Build();

using var sharedHost = new Process();

bool sharedHostStarted = false;

const int sharedPort = 5093;

string actualBaseUrl =
    $"http://127.0.0.1:{sharedPort}";

string backendRoot =
    Environment.GetEnvironmentVariable(
        "SOLOMATE_TEST_BACKEND_ROOT")
    ?? throw new InvalidOperationException(
        "Backend root missing.");

string dotnetPath =
    Environment.GetEnvironmentVariable(
        "SOLOMATE_TEST_DOTNET")
    ?? throw new InvalidOperationException(
        "Dotnet path missing.");

string backendDll = Path.Combine(
    backendRoot,
    "bin",
    "Release",
    "net8.0",
    "Solo_Mate-backend.dll");

if (!File.Exists(backendDll))
    throw new InvalidOperationException(
        "Original backend Release assembly missing.");

app.UseSwagger();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers()
    .RequireAuthorization();

int passed = 0;

var fixtureIds = new[]
{
    Guid.NewGuid(),
    Guid.NewGuid(),
    Guid.NewGuid(),
    Guid.NewGuid()
};

var adminId = fixtureIds[0];
var actorId = fixtureIds[1];
var buddyId = fixtureIds[2];
var outsiderId = fixtureIds[3];

string prefix =
    "SMAPI" + Guid.NewGuid().ToString("N")[..12];

var families = fixtureIds.ToDictionary(
    id => id,
    _ => Guid.NewGuid());

var tokens = new Dictionary<Guid, string>();

bool fixturesStarted = false;

void Check(string name, bool condition)
{
    if (!condition)
        throw new Exception("FAIL: " + name);

    passed++;
    Console.WriteLine("PASS: " + name);
}

await using (var scope =
    app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider
        .GetRequiredService<AppDbContext>();

    Check("API01 - Isolated database target",
        db.Database.GetDbConnection().Database == database);

    Check("API02 - Database reachable",
        await db.Database.CanConnectAsync());

    var migrations = (await db.Database
        .GetAppliedMigrationsAsync()).ToArray();

    Check("API03 - Release08 schema",
        migrations.Length == 9 &&
        migrations.Last() ==
            "20261202022824_HelpAssignmentsAllowReassignment" &&
        !(await db.Database
            .GetPendingMigrationsAsync()).Any());

    var connectMe = scope.ServiceProvider
        .GetRequiredService<IConnectMeService>();

    var messageService = scope.ServiceProvider
        .GetRequiredService<IMessageService>();

    Check("API04 - Unified service DI",
        connectMe is ConnectMeService);

    Check("API05 - Message service DI",
        messageService is ConnectMeMessageService);

    Check("API06 - Scoped service lifetime",
        ReferenceEquals(connectMe,
            scope.ServiceProvider
                .GetRequiredService<IConnectMeService>()));
}

var actions = app.Services
    .GetRequiredService<IActionDescriptorCollectionProvider>()
    .ActionDescriptors.Items
    .OfType<ControllerActionDescriptor>()
    .Where(action =>
        action.ControllerTypeInfo.AsType() ==
            typeof(ConnectMeController) ||
        action.ControllerTypeInfo.AsType() ==
            typeof(ConnectMeMessagesController))
    .ToArray();

// 25 original actions + GET/PUT discovery-preferences (PR #30).
Check("API07 - Exactly 27 controller actions",
    actions.Length == 27);

Check("API08 - No DeleteForEveryone endpoint",
    !actions.Any(action =>
        action.ActionName.Contains("DeleteForEveryone",
            StringComparison.OrdinalIgnoreCase)));

try
{
    // Isolate fixture initialization variables and
    // dispose the fixture context before HTTP testing.
    {
    await using var scope =
        app.Services.CreateAsyncScope();

    var db = scope.ServiceProvider
        .GetRequiredService<AppDbContext>();

    if (db.Database.GetDbConnection().Database != database ||
        !string.Equals(
            db.Database.GetDbConnection().DataSource,
            @"(localdb)\MSSQLLocalDB",
            StringComparison.OrdinalIgnoreCase))
    {
        throw new InvalidOperationException(
            "Unsafe test database target.");
    }

    var executor = new ConnectMeTransactionExecutor(db);

    var signer = scope.ServiceProvider
        .GetRequiredService<IJwtTokenService>();

    fixturesStarted = true;

    await executor.ExecuteAsync(ct =>
    {
        foreach (Guid id in fixtureIds)
        {
            var account = new User
            {
                UserId = id,
                FullName = prefix + " Traveler",
                Email = $"{id:N}@example.invalid",
                Role = id == adminId
                    ? UserRole.SystemAdministrator
                    : UserRole.Traveler,
                IsActive = true,
                IsEmailVerified = true,
                CreatedAt = DateTime.UtcNow
            };

            db.Users.Add(account);

            db.Set<RefreshSession>().Add(
                new RefreshSession
                {
                    SessionId = Guid.NewGuid(),
                    UserId = id,
                    TokenFamilyId = families[id],
                    TokenHash =
                        RandomNumberGenerator.GetBytes(32),
                    CreatedAt = DateTime.UtcNow,
                    ExpiresAt =
                        DateTime.UtcNow.AddHours(2)
                });

            if (id != adminId)
            {
                db.Set<Profile>().Add(new Profile
                {
                    UserId = id,
                    DisplayName = prefix + " Traveler",
                    CountryCode = "LK"
                });

                db.Set<DiscoveryPreference>().Add(
                    new DiscoveryPreference
                    {
                        UserId = id,
                        DiscoveryEnabled = true,
                        ShowOnlineStatus = false,
                        NearMeEnabled = false,
                        UpdatedAtUtc = DateTimeOffset.UtcNow
                    });
            }

            tokens[id] = signer.GenerateAccessToken(
                account, families[id]).AccessToken;
        }

        return Task.FromResult(true);
    });

    Console.WriteLine(
        "Synthetic JWT fixtures created: " +
        string.Join(",", fixtureIds));
    }

    // The original backend process is started below.

try
{
    var listener = new System.Net.Sockets.TcpListener(
        IPAddress.Loopback, sharedPort);

    try
    {
        listener.Start();
    }
    finally
    {
        listener.Stop();
    }

    sharedHost.StartInfo = new ProcessStartInfo
    {
        FileName = dotnetPath,
        WorkingDirectory = backendRoot,
        UseShellExecute = false,
        CreateNoWindow = true
    };

    sharedHost.StartInfo.ArgumentList.Add(backendDll);
    sharedHost.StartInfo.ArgumentList.Add("--urls");
    sharedHost.StartInfo.ArgumentList.Add(actualBaseUrl);

    var env = sharedHost.StartInfo.Environment;

    env["ASPNETCORE_ENVIRONMENT"] = "Development";
    env["DOTNET_ENVIRONMENT"] = "Development";
    env["Jwt__Enabled"] = "true";
    env["ConnectMe__Enabled"] = "true";
    env["ConnectMe__SignalR__Enabled"] = "true";
    env["Administration__Enabled"] = "false";

    env["Jwt__Issuer"] = issuer;
    env["Jwt__Audience"] = audience;
    env["Jwt__SigningKey"] = signingKey;
    env["ConnectMe__CursorSigningKey"] = cursorKey;

    env["ConnectionStrings__SoloMate"] =
        connectionString;

    env["Logging__LogLevel__Default"] = "Warning";

    if (!sharedHost.Start())
        throw new InvalidOperationException(
            "Original backend process failed to start.");

    sharedHostStarted = true;

    Console.WriteLine(
        "Actual shared backend PID: " + sharedHost.Id);

    using var client = new HttpClient
    {
        BaseAddress = new Uri(actualBaseUrl),
        Timeout = TimeSpan.FromSeconds(10)
    };

    bool ready = false;

    for (int attempt = 0; attempt < 60; attempt++)
    {
        if (sharedHost.HasExited)
            throw new InvalidOperationException(
                "Original backend exited during startup.");

        try
        {
            using var health = await client.GetAsync(
                "/api/health");

            if (health.StatusCode == HttpStatusCode.OK)
            {
                ready = true;
                break;
            }
        }
        catch (HttpRequestException)
        {
        }
        catch (TaskCanceledException)
        {
        }

        await Task.Delay(500);
    }

    if (!ready)
        throw new InvalidOperationException(
            "Original backend startup verification timed out.");

    Console.WriteLine(
        "Original backend HTTP listener: VERIFIED");

    var swaggerText = await client.GetStringAsync(
        "/swagger/v1/swagger.json");

    using var swagger = JsonDocument.Parse(swaggerText);

    var routes = swagger.RootElement
        .GetProperty("paths")
        .EnumerateObject()
        .Where(path => path.Name.StartsWith(
            "/api/v1/connect-me"))
        .ToArray();

    int operationCount = routes.Sum(path =>
        path.Value.EnumerateObject().Count(operation =>
            operation.Name is
                "get" or "post" or "put" or
                "patch" or "delete"));

    Check("API09 - Swagger exposes 27 operations",
        operationCount == 27);

    Check("API10 - Swagger bearer definition",
        swagger.RootElement
            .GetProperty("components")
            .GetProperty("securitySchemes")
            .TryGetProperty(
                "ConnectMeBearer", out _));

    Check("API11 - Swagger operation security",
        routes.SelectMany(path =>
            path.Value.EnumerateObject())
            .Where(operation =>
                operation.Name is "get" or "post" or
                    "put" or "patch" or "delete")
            .All(operation =>
                operation.Value.TryGetProperty(
                    "security", out var security) &&
                security.GetArrayLength() > 0));

    var anonymous = await client.GetAsync(
        "/api/v1/connect-me/travelers");

    Check("API12 - Anonymous request denied",
        anonymous.StatusCode ==
            HttpStatusCode.Unauthorized);

    client.DefaultRequestHeaders.Authorization =
        new AuthenticationHeaderValue(
            "Bearer", "invalid-token");

    var invalid = await client.GetAsync(
        "/api/v1/connect-me/travelers");

    Check("API13 - Invalid JWT denied",
        invalid.StatusCode ==
            HttpStatusCode.Unauthorized);

    void Authenticate(Guid userId)
    {
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue(
                "Bearer", tokens[userId]);
    }

    void Expect(
        string name,
        HttpResponseMessage response,
        HttpStatusCode expected)
    {
        Console.WriteLine(
            $"HTTP {name}: {(int)response.StatusCode}, " +
            $"expected {(int)expected}");

        Check(name, response.StatusCode == expected);
    }

    async Task<T> Read<T>(HttpResponseMessage response)
    {
        return await response.Content.ReadFromJsonAsync<T>()
            ?? throw new InvalidOperationException(
                "Expected JSON response.");
    }

    Authenticate(adminId);

    var wrongRole = await client.GetAsync(
        "/api/v1/connect-me/travelers");

    Expect("API14 - Wrong role denied",
        wrongRole, HttpStatusCode.Forbidden);

    string unknownToken;

    await using (var scope =
        app.Services.CreateAsyncScope())
    {
        var signer = scope.ServiceProvider
            .GetRequiredService<IJwtTokenService>();

        unknownToken = signer.GenerateAccessToken(
            new User
            {
                UserId = Guid.NewGuid(),
                Role = UserRole.Traveler,
                IsActive = true,
                IsEmailVerified = true
            },
            Guid.NewGuid()).AccessToken;
    }

    client.DefaultRequestHeaders.Authorization =
        new AuthenticationHeaderValue(
            "Bearer", unknownToken);

    var unknown = await client.GetAsync(
        "/api/v1/connect-me/travelers");

    Expect("API15 - Unknown traveler denied",
        unknown, HttpStatusCode.Unauthorized);

    Authenticate(actorId);

    var invalidRequest = await client.PostAsJsonAsync(
        "/api/v1/connect-me/requests",
        new { recipientId = Guid.Empty });

    Expect("API16 - Invalid request rejected",
        invalidRequest, HttpStatusCode.BadRequest);

    var unavailable = await client.PostAsJsonAsync(
        $"/api/v1/connect-me/chat/messages/{Guid.NewGuid()}/delete-for-everyone",
        new { operationId = Guid.NewGuid() });

    Expect("API17 - Unapproved endpoint absent",
        unavailable, HttpStatusCode.NotFound);

    var discovery = await client.GetAsync(
        "/api/v1/connect-me/travelers" +
        $"?searchTerm={prefix}&limit=50");

    Expect("API18 - Valid traveler discovery",
        discovery, HttpStatusCode.OK);

    var discoveryPage =
        await Read<TravelerDiscoveryPageDto>(discovery);

    Check("API19 - Discovery actor isolation",
        discoveryPage.Travelers.Count == 2 &&
        discoveryPage.Travelers.All(item =>
            item.UserId == buddyId ||
            item.UserId == outsiderId));

    var profile = await client.GetAsync(
        $"/api/v1/connect-me/travelers/{buddyId}");

    Expect("API20 - Authorized traveler profile",
        profile, HttpStatusCode.OK);

    Check("API21 - Private response cache disabled",
        profile.Headers.CacheControl?.NoStore == true);

    var requestResponse = await client.PostAsJsonAsync(
        "/api/v1/connect-me/requests",
        new { recipientId = buddyId });

    Expect("API22 - Send connection request",
        requestResponse, HttpStatusCode.OK);

    var connectionRequest =
        await Read<ConnectionRequestResponseDto>(
            requestResponse);

    Check("API23 - Server authenticated identity",
        connectionRequest.SenderId == actorId &&
        connectionRequest.RecipientId == buddyId &&
        connectionRequest.Status == "Pending" &&
        connectionRequest.Version.Length == 8);

    string acceptRoute =
        $"/api/v1/connect-me/requests/" +
        $"{connectionRequest.RequestId}/accept";

    Authenticate(outsiderId);

    var outsiderAccept = await client.PostAsJsonAsync(
        acceptRoute,
        new
        {
            expectedVersion =
                connectionRequest.Version
        });

    Expect("API24 - Outsider cannot accept request",
        outsiderAccept, HttpStatusCode.Forbidden);

    Authenticate(buddyId);

    var acceptedResponse = await client.PostAsJsonAsync(
        acceptRoute,
        new
        {
            expectedVersion =
                connectionRequest.Version
        });

    Expect("API25 - Recipient accepts connection",
        acceptedResponse, HttpStatusCode.OK);

    var accepted =
        await Read<AcceptConnectionRequestResponseDto>(
            acceptedResponse);

    Guid connectionId = accepted.ConnectionId;

    Check("API26 - Accepted persisted relationship",
        connectionId != Guid.Empty &&
        accepted.Request.Status == "Accepted");

    Authenticate(actorId);

    var connectionResponse = await client.GetAsync(
        "/api/v1/connect-me/connections");

    var connectionList =
        await Read<List<ConnectionResponseDto>>(
            connectionResponse);

    Check("API27 - Connections returned to participant",
        connectionResponse.StatusCode == HttpStatusCode.OK &&
        connectionList.Any(item =>
            item.ConnectionId == connectionId &&
            item.TravelerId == buddyId &&
            item.Status == "Active"));

    async Task<HttpStatusCode> NegotiateAsync(string? token)
    {
        // Independent client prevents inherited REST
        // authentication headers and cookies.
        using var handler = new HttpClientHandler
        {
            UseCookies = false,
            AllowAutoRedirect = false
        };

        using var negotiateClient = new HttpClient(handler)
        {
            BaseAddress = new Uri(actualBaseUrl),
            Timeout = TimeSpan.FromSeconds(10)
        };

        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            "/hubs/chat/negotiate?negotiateVersion=1");

        if (token is not null)
        {
            request.Headers.Authorization =
                new AuthenticationHeaderValue(
                    "Bearer", token);
        }

        using var response =
            await negotiateClient.SendAsync(request);

        Console.WriteLine(
            $"SignalR negotiate: " +
            $"mode={(token is null ? "Anonymous" : "Bearer")}, " +
            $"HTTP={(int)response.StatusCode}");

        return response.StatusCode;
    }

    Check("SR01 - Anonymous negotiate rejected",
        await NegotiateAsync(null) ==
            HttpStatusCode.Unauthorized);

    Check("SR02 - Invalid JWT negotiate rejected",
        await NegotiateAsync("invalid-token") ==
            HttpStatusCode.Unauthorized);

    Check("SR03 - Administrator negotiate rejected",
        await NegotiateAsync(tokens[adminId]) ==
            HttpStatusCode.Forbidden);

    Check("SR04 - Unknown account negotiate rejected",
        await NegotiateAsync(unknownToken) ==
            HttpStatusCode.Unauthorized);

    Check("SR05 - Active traveler negotiate accepted",
        await NegotiateAsync(tokens[actorId]) ==
            HttpStatusCode.OK);

    await using var actorSocket =
        await SignalRProbe.ConnectAsync(
            actualBaseUrl, tokens[actorId]);

    Check("SR06 - Actor WebSocket handshake", true);

    await using var buddySocket =
        await SignalRProbe.ConnectAsync(
            actualBaseUrl, tokens[buddyId]);

    Check("SR07 - Buddy WebSocket handshake", true);

    await using var buddySecondDevice =
        await SignalRProbe.ConnectAsync(
            actualBaseUrl, tokens[buddyId]);

    Check("SR08 - Independent second-device handshake",
        true);

    await using var outsiderSocket =
        await SignalRProbe.ConnectAsync(
            actualBaseUrl, tokens[outsiderId]);

    Check("SR09 - Outsider authenticated independently",
        true);

    Check("SR10 - Actor initially unsubscribed",
        !await actorSocket.VerifyAsync(connectionId));

    Check("SR11 - Actor can join conversation",
        await actorSocket.JoinAsync(connectionId));

    Check("SR12 - Buddy can join conversation",
        await buddySocket.JoinAsync(connectionId));

    Check("SR13 - Second device can independently join",
        await buddySecondDevice.JoinAsync(connectionId));

    Check("SR14 - Actor subscription verified",
        await actorSocket.VerifyAsync(connectionId));

    Check("SR15 - Outsider join rejected",
        !await outsiderSocket.JoinAsync(connectionId));

    Check("SR16 - Outsider subscription absent",
        !await outsiderSocket.VerifyAsync(connectionId));

    Check("SR17 - Unknown conversation rejected",
        !await actorSocket.JoinAsync(Guid.NewGuid()));

    Check("SR18 - Empty conversation rejected",
        !await actorSocket.JoinAsync(Guid.Empty));

    var messageBody = new
    {
        connectionId,
        clientMessageId = Guid.NewGuid(),
        kind = "Text",
        text = "Synthetic Connect Me HTTP message"
    };

    var messageResponse = await client.PostAsJsonAsync(
        "/api/v1/connect-me/chat/messages",
        messageBody);

    Expect("API28 - Authorized message sent",
        messageResponse, HttpStatusCode.OK);

    var message =
        await Read<MessageResponseDto>(
            messageResponse);

    Check("API29 - Authenticated message sender",
        message.SenderId == actorId &&
        message.ConnectionId == connectionId &&
        message.Sequence == 1 &&
        message.Version.Length == 8);

    Check("SR19 - Sender receives committed refresh",
        await actorSocket.WaitForRefreshAsync(0));

    Check("SR20 - Buddy receives committed refresh",
        await buddySocket.WaitForRefreshAsync(0));

    Check("SR21 - Second device receives refresh",
        await buddySecondDevice.WaitForRefreshAsync(0));

    Check("SR22 - Outsider receives no refresh",
        !await outsiderSocket.WaitForRefreshAsync(0, 1000));

    Check("SR23 - Event payload contains no private data",
        actorSocket.PayloadSafe &&
        buddySocket.PayloadSafe &&
        buddySecondDevice.PayloadSafe &&
        outsiderSocket.PayloadSafe);

    await using (var deliveryScope =
        app.Services.CreateAsyncScope())
    {
        var deliveryDb = deliveryScope.ServiceProvider
            .GetRequiredService<AppDbContext>();

        Check("SR24 - Event corresponds to committed SQL message",
            await deliveryDb.Messages.AnyAsync(item =>
                item.MessageId == message.MessageId &&
                item.ConnectionId == connectionId));
    }

    var replayResponse = await client.PostAsJsonAsync(
        "/api/v1/connect-me/chat/messages",
        messageBody);

    var replay =
        await Read<MessageResponseDto>(
            replayResponse);

    Check("API30 - Equivalent send retry",
        replayResponse.StatusCode == HttpStatusCode.OK &&
        replay.MessageId == message.MessageId &&
        replay.Sequence == message.Sequence);

    string historyRoute =
        $"/api/v1/connect-me/chat/connections/" +
        $"{connectionId}/messages";

    Authenticate(buddyId);

    var historyResponse = await client.GetAsync(
        historyRoute);

    var history =
        await Read<MessageHistoryPageDto>(
            historyResponse);

    Check("API31 - Participant reads message history",
        historyResponse.StatusCode == HttpStatusCode.OK &&
        history.Messages.Count == 1 &&
        history.Messages[0].MessageId ==
            message.MessageId);

    Authenticate(outsiderId);

    var outsiderHistory = await client.GetAsync(
        historyRoute);

    Expect("API32 - Outsider history denied",
        outsiderHistory, HttpStatusCode.Forbidden);

    Authenticate(buddyId);

    var delivered = await client.PostAsJsonAsync(
        "/api/v1/connect-me/chat/receipts/delivered",
        new { messageId = message.MessageId });

    Expect("API33 - Authorized delivery receipt",
        delivered, HttpStatusCode.NoContent);

    var readReceipt = await client.PostAsJsonAsync(
        "/api/v1/connect-me/chat/receipts/read",
        new
        {
            connectionId,
            throughSequence = message.Sequence
        });

    Expect("API34 - Authorized read receipt",
        readReceipt, HttpStatusCode.NoContent);

    var reportResponse = await client.PostAsJsonAsync(
        "/api/v1/connect-me/reports",
        new
        {
            travelerId = actorId,
            messageId = message.MessageId,
            category = "Harassment",
            description = "Synthetic HTTP report"
        });

    Expect("API35 - Authorized message evidence report",
        reportResponse, HttpStatusCode.OK);

    var report =
        await Read<ReportTravelerResponseDto>(
            reportResponse);

    Check("API36 - Open report returned",
        report.ReportId != Guid.Empty &&
        report.Status == "Open");

    await actorSocket.DrainAsync();
    await buddySocket.DrainAsync();
    await buddySecondDevice.DrainAsync();

    int actorBeforeBlock = actorSocket.RefreshCount;
    int buddyBeforeBlock = buddySocket.RefreshCount;
    int deviceBeforeBlock = buddySecondDevice.RefreshCount;

    var blockResponse = await client.PostAsJsonAsync(
        "/api/v1/connect-me/blocks",
        new { travelerId = actorId });

    Expect("API37 - Directional block",
        blockResponse, HttpStatusCode.NoContent);

    var blocksResponse = await client.GetAsync(
        "/api/v1/connect-me/blocks");

    var blockedTravelers =
        await Read<List<BlockedTravelerDto>>(
            blocksResponse);

    Check("API38 - Actor block list",
        blocksResponse.StatusCode == HttpStatusCode.OK &&
        blockedTravelers.Any(item =>
            item.TravelerId == actorId));

    Authenticate(actorId);

    var blockedSend = await client.PostAsJsonAsync(
        "/api/v1/connect-me/chat/messages",
        new
        {
            connectionId,
            clientMessageId = Guid.NewGuid(),
            kind = "Text",
            text = "Must not persist"
        });

    Console.WriteLine(
        $"HTTP blocked send: {(int)blockedSend.StatusCode}");

    Check("API39 - Blocked communication denied",
        blockedSend.StatusCode is
            HttpStatusCode.Forbidden or
            HttpStatusCode.BadRequest);

    Check("SR25 - Block revokes actor subscription",
        !await actorSocket.VerifyAsync(connectionId));

    Check("SR26 - Block revokes buddy subscription",
        !await buddySocket.VerifyAsync(connectionId));

    Check("SR27 - Block revokes second-device subscription",
        !await buddySecondDevice.VerifyAsync(connectionId));

    Check("SR28 - Blocked actor cannot rejoin",
        !await actorSocket.JoinAsync(connectionId));

    Check("SR29 - Blocking user cannot rejoin",
        !await buddySocket.JoinAsync(connectionId));

    Check("SR30 - Blocked send creates no sender refresh",
        !await actorSocket.WaitForRefreshAsync(
            actorBeforeBlock, 750));

    Check("SR31 - Blocked send creates no buddy refresh",
        !await buddySocket.WaitForRefreshAsync(
            buddyBeforeBlock, 750));

    Check("SR32 - Blocked send creates no device refresh",
        !await buddySecondDevice.WaitForRefreshAsync(
            deviceBeforeBlock, 750));

    var oldHistoryResponse = await client.GetAsync(
        historyRoute);

    var oldHistory =
        await Read<MessageHistoryPageDto>(
            oldHistoryResponse);

    Check("API40 - Blocked historical access preserved",
        oldHistoryResponse.StatusCode == HttpStatusCode.OK &&
        oldHistory.Messages.Count == 1 &&
        oldHistory.Messages[0].MessageId ==
            message.MessageId);

    Authenticate(buddyId);

    var unblockResponse = await client.DeleteAsync(
        $"/api/v1/connect-me/blocks/{actorId}");

    Expect("API41 - Own directional unblock",
        unblockResponse, HttpStatusCode.NoContent);

    Authenticate(actorId);

    Check("SR33 - Unblock does not restore old subscription",
        !await actorSocket.VerifyAsync(connectionId) &&
        !await buddySocket.VerifyAsync(connectionId));

    Check("SR34 - Actor explicitly rejoins",
        await actorSocket.JoinAsync(connectionId));

    Check("SR35 - Buddy explicitly rejoins",
        await buddySocket.JoinAsync(connectionId));

    Check("SR36 - Second device rejoins",
        await buddySecondDevice.JoinAsync(connectionId));

    Check("SR37 - Second device can leave independently",
        await buddySecondDevice.LeaveAsync(connectionId) &&
        !await buddySecondDevice.VerifyAsync(connectionId));

    Check("SR38 - First device subscription retained",
        await buddySocket.VerifyAsync(connectionId));

    await using var reconnectedSocket =
        await SignalRProbe.ConnectAsync(
            actualBaseUrl, tokens[buddyId]);

    Check("SR39 - Reconnected session starts unsubscribed",
        !await reconnectedSocket.VerifyAsync(connectionId));

    Check("SR40 - Reconnected session reauthorized",
        await reconnectedSocket.JoinAsync(connectionId));

    int buddyBeforeRestore = buddySocket.RefreshCount;
    int deviceBeforeRestore = buddySecondDevice.RefreshCount;

    Authenticate(buddyId);

    string recoveryRoute =
        $"/api/v1/connect-me/chat/connections/{connectionId}/changes";

    var recoveryBaselineResponse =
        await client.GetAsync(recoveryRoute);

    var recoveryBaseline =
        await Read<ChangeFeedPageDto>(
            recoveryBaselineResponse);

    Check("ADV01 - Recovery baseline cursor issued",
        recoveryBaselineResponse.StatusCode ==
            HttpStatusCode.OK &&
        !recoveryBaseline.ResetRequired &&
        !string.IsNullOrWhiteSpace(
            recoveryBaseline.NextCursor));

    Check("ADV02 - Offline device subscription absent",
        !await buddySecondDevice.VerifyAsync(
            connectionId));

    string recoveryCursor =
        recoveryBaseline.NextCursor!;

    Authenticate(actorId);

    var secondMessageResponse =
        await client.PostAsJsonAsync(
            "/api/v1/connect-me/chat/messages",
            new
            {
                connectionId,
                clientMessageId = Guid.NewGuid(),
                kind = "Text",
                text = "Communication restored"
            });

    Expect("API42 - Communication restored",
        secondMessageResponse, HttpStatusCode.OK);

    var secondMessage =
        await Read<MessageResponseDto>(
            secondMessageResponse);

    Check("API43 - No unauthorized message persisted",
        secondMessage.Sequence == 2);

    Check("SR41 - Restored communication refresh",
        await buddySocket.WaitForRefreshAsync(
            buddyBeforeRestore));

    Check("SR42 - Reconnected session receives refresh",
        await reconnectedSocket.WaitForRefreshAsync(0));

    Check("SR43 - Left device receives no refresh",
        !await buddySecondDevice.WaitForRefreshAsync(
            deviceBeforeRestore, 1000));

    Check("SR44 - Reconnected payload remains private",
        reconnectedSocket.PayloadSafe &&
        buddySocket.PayloadSafe);

    Authenticate(buddyId);

    var recoveredResponse = await client.GetAsync(
        recoveryRoute +
        "?cursor=" +
        Uri.EscapeDataString(recoveryCursor));

    var recovered =
        await Read<ChangeFeedPageDto>(
            recoveredResponse);

    Check("ADV03 - Missed change feed retrieved",
        recoveredResponse.StatusCode ==
            HttpStatusCode.OK &&
        !recovered.ResetRequired &&
        recovered.Items.Count > 0);

    Check("ADV04 - Recovered events remain minimal",
        recovered.Items.All(item =>
            item.EventType == "RefreshRequired"));

    Check("ADV05 - Recovery cursor advances",
        !string.IsNullOrWhiteSpace(
            recovered.NextCursor) &&
        recovered.NextCursor != recoveryCursor);

    var recoveredHistoryResponse =
        await client.GetAsync(historyRoute);

    var recoveredHistory =
        await Read<MessageHistoryPageDto>(
            recoveredHistoryResponse);

    Check("ADV06 - Missed committed message recovered",
        recoveredHistoryResponse.StatusCode ==
            HttpStatusCode.OK &&
        recoveredHistory.Messages.Any(item =>
            item.MessageId ==
                secondMessage.MessageId));

    Authenticate(outsiderId);

    var stolenCursorResponse =
        await client.GetAsync(
            recoveryRoute +
            "?cursor=" +
            Uri.EscapeDataString(recoveryCursor));

    Check("ADV07 - Outsider cannot reuse recovery cursor",
        stolenCursorResponse.StatusCode is
            HttpStatusCode.Forbidden or
            HttpStatusCode.BadRequest);

    Authenticate(actorId);

    var inboxResponse = await client.GetAsync(
        "/api/v1/connect-me/chat/inbox");

    var inbox =
        await Read<ChatInboxPageDto>(inboxResponse);

    Check("API44 - Authenticated conversation inbox",
        inboxResponse.StatusCode == HttpStatusCode.OK &&
        inbox.Conversations.Any(item =>
            item.ConnectionId == connectionId));

    var changeResponse = await client.GetAsync(
        $"/api/v1/connect-me/chat/connections/{connectionId}/changes");

    var changes =
        await Read<ChangeFeedPageDto>(
            changeResponse);

    Check("API45 - Durable change synchronization",
        changeResponse.StatusCode == HttpStatusCode.OK &&
        !changes.ResetRequired &&
        changes.NextCursor is not null &&
        changes.Items.Count > 0 &&
        changes.Items.All(item =>
            item.EventType == "RefreshRequired"));

    await actorSocket.DrainAsync();
    await buddySocket.DrainAsync();
    await reconnectedSocket.DrainAsync();

    Check("ADV08 - Conversation active before revocation",
        await actorSocket.VerifyAsync(connectionId) &&
        await buddySocket.VerifyAsync(connectionId) &&
        await reconnectedSocket.VerifyAsync(connectionId));

    int revokedBuddyCount =
        buddySocket.RefreshCount;

    int revokedReconnectCount =
        reconnectedSocket.RefreshCount;

    int authorizedActorCount =
        actorSocket.RefreshCount;

    await using (var activeRevokeScope =
        app.Services.CreateAsyncScope())
    {
        var activeRevokeDb =
            activeRevokeScope.ServiceProvider
                .GetRequiredService<AppDbContext>();

        int affected =
            await activeRevokeDb.Set<RefreshSession>()
                .Where(item =>
                    item.UserId == buddyId &&
                    item.TokenFamilyId == families[buddyId] &&
                    item.RevokedAt == null)
                .ExecuteUpdateAsync(setters =>
                    setters.SetProperty(
                        item => item.RevokedAt,
                        DateTime.UtcNow));

        Check("ADV09 - Synthetic buddy family revoked",
            affected == 1);
    }

    try
    {
        Check("ADV10 - Revoked family negotiate rejected",
            await NegotiateAsync(tokens[buddyId]) ==
                HttpStatusCode.Unauthorized);

        Authenticate(actorId);

        // Reuse an already committed message identifier.
        // No third message should be created.
        var revocationReplay =
            await client.PostAsJsonAsync(
                "/api/v1/connect-me/chat/messages",
                messageBody);

        var revocationReplayMessage =
            await Read<MessageResponseDto>(
                revocationReplay);

        Check("ADV11 - Authorized committed replay preserved",
            revocationReplay.StatusCode ==
                HttpStatusCode.OK &&
            revocationReplayMessage.MessageId ==
                message.MessageId);

        Check("ADV12 - Eligible sender still receives refresh",
            await actorSocket.WaitForRefreshAsync(
                authorizedActorCount));

        Check("ADV13 - Revoked buddy receives no refresh",
            !await buddySocket.WaitForRefreshAsync(
                revokedBuddyCount, 1000));

        Check("ADV14 - Revoked second session receives no refresh",
            !await reconnectedSocket.WaitForRefreshAsync(
                revokedReconnectCount, 1000));

        Check("ADV15 - Revoked live session cannot rejoin",
            !await buddySocket.JoinAsync(
                connectionId));

        Authenticate(buddyId);

        var revokedRest =
            await client.GetAsync(historyRoute);

        Check("ADV16 - Revoked family REST access denied",
            revokedRest.StatusCode ==
                HttpStatusCode.Unauthorized);

        Authenticate(actorId);

        await using (var activeSqlScope =
            app.Services.CreateAsyncScope())
        {
            var activeSqlDb =
                activeSqlScope.ServiceProvider
                    .GetRequiredService<AppDbContext>();

            Check("ADV17 - Idempotent replay creates no duplicate",
                await activeSqlDb.Messages.CountAsync(
                    item => item.ConnectionId ==
                        connectionId) == 2);
        }
    }
    finally
    {
        // Restore only the synthetic test session.
        // Required by the original HTTP regression checks.
        await using var restoreScope =
            app.Services.CreateAsyncScope();

        var restoreDb =
            restoreScope.ServiceProvider
                .GetRequiredService<AppDbContext>();

        await restoreDb.Set<RefreshSession>()
            .Where(item =>
                item.UserId == buddyId &&
                item.TokenFamilyId == families[buddyId])
            .ExecuteUpdateAsync(setters =>
                setters.SetProperty(
                    item => item.RevokedAt,
                    (DateTime?)null));
    }

    Check("ADV18 - Restored fixture can authenticate",
        await NegotiateAsync(tokens[buddyId]) ==
            HttpStatusCode.OK);

    await using var freshBuddySocket =
        await SignalRProbe.ConnectAsync(
            actualBaseUrl,
            tokens[buddyId]);

    Check("ADV19 - Fresh session starts unsubscribed",
        !await freshBuddySocket.VerifyAsync(
            connectionId));

    Check("ADV20 - Fresh session explicitly authorized",
        await freshBuddySocket.JoinAsync(
            connectionId));

    Authenticate(actorId);

    // Signed expired token using the existing synthetic
    // account, token family, issuer, audience and signing key.

    var originalJwt =
        new JwtSecurityTokenHandler()
            .ReadJwtToken(tokens[buddyId]);

    var expiredPayload = new JwtPayload();

    foreach (var claim in originalJwt.Payload)
        expiredPayload[claim.Key] = claim.Value;

    var expiredNow = DateTimeOffset.UtcNow;

    expiredPayload["iat"] =
        expiredNow.AddMinutes(-12).ToUnixTimeSeconds();

    expiredPayload["exp"] =
        expiredNow.AddMinutes(-2).ToUnixTimeSeconds();

    expiredPayload["jti"] =
        Guid.NewGuid().ToString("D");

    if (expiredPayload.ContainsKey("nbf"))
        expiredPayload["nbf"] =
            expiredNow.AddMinutes(-12)
                .ToUnixTimeSeconds();

    var expiredJwt = new JwtSecurityToken(
        new JwtHeader(
            new SigningCredentials(
                new SymmetricSecurityKey(
                    Convert.FromBase64String(signingKey)),
                SecurityAlgorithms.HmacSha256)),
        expiredPayload);

    string expiredToken =
        new JwtSecurityTokenHandler()
            .WriteToken(expiredJwt);

    Check("SEC01 - Expired signed JWT rejected by hub",
        await NegotiateAsync(expiredToken) ==
            HttpStatusCode.Unauthorized);

    client.DefaultRequestHeaders.Authorization =
        new AuthenticationHeaderValue(
            "Bearer", expiredToken);

    var expiredRestResponse =
        await client.GetAsync(historyRoute);

    Check("SEC02 - Expired signed JWT rejected by REST",
        expiredRestResponse.StatusCode ==
            HttpStatusCode.Unauthorized);

    Check("SEC03 - Unexpired control token accepted",
        await NegotiateAsync(tokens[buddyId]) ==
            HttpStatusCode.OK);

    Authenticate(actorId);

    await actorSocket.DrainAsync();
    await freshBuddySocket.DrainAsync();

    Check("SEC04 - Active session before restriction",
        await freshBuddySocket.VerifyAsync(
            connectionId));

    Guid liveRestrictionId = Guid.NewGuid();

    await using (var liveRestrictionScope =
        app.Services.CreateAsyncScope())
    {
        var liveRestrictionDb =
            liveRestrictionScope.ServiceProvider
                .GetRequiredService<AppDbContext>();

        liveRestrictionDb.AccountRestrictions.Add(
            new AccountRestriction
            {
                RestrictionId = liveRestrictionId,
                UserId = buddyId,
                AdminUserId = adminId,
                Reason = "Synthetic active SignalR restriction",
                CreatedAt = DateTimeOffset.UtcNow
            });

        await liveRestrictionDb.SaveChangesAsync();
    }

    try
    {
        int restrictedRefreshCount =
            freshBuddySocket.RefreshCount;

        Authenticate(actorId);

        var restrictedLiveSend =
            await client.PostAsJsonAsync(
                "/api/v1/connect-me/chat/messages",
                messageBody);

        Check("SEC05 - Restricted relationship rejects send",
            restrictedLiveSend.StatusCode is
                HttpStatusCode.Forbidden or
                HttpStatusCode.BadRequest);

        Check("SEC06 - Restricted recipient gets no refresh",
            !await freshBuddySocket.WaitForRefreshAsync(
                restrictedRefreshCount, 1000));

        Check("SEC07 - Restricted live subscription denied",
            !await freshBuddySocket.VerifyAsync(
                connectionId));

        Check("SEC08 - Restricted session cannot rejoin",
            !await freshBuddySocket.JoinAsync(
                connectionId));

        Authenticate(buddyId);

        var liveRestrictedHistory =
            await client.GetAsync(historyRoute);

        Check("SEC09 - Restricted REST history denied",
            liveRestrictedHistory.StatusCode is
                HttpStatusCode.Unauthorized or
                HttpStatusCode.Forbidden);
    }
    finally
    {
        await using var removeRestrictionScope =
            app.Services.CreateAsyncScope();

        var removeRestrictionDb =
            removeRestrictionScope.ServiceProvider
                .GetRequiredService<AppDbContext>();

        await removeRestrictionDb.AccountRestrictions
            .Where(item =>
                item.RestrictionId == liveRestrictionId &&
                item.UserId == buddyId &&
                item.AdminUserId == adminId)
            .ExecuteDeleteAsync();
    }

    Check("SEC10 - Restored fixture explicitly rejoins",
        await freshBuddySocket.JoinAsync(
            connectionId));

    Authenticate(actorId);

    var shortOriginal =
        new JwtSecurityTokenHandler()
            .ReadJwtToken(tokens[buddyId]);

    var shortPayload = new JwtPayload();

    foreach (var claim in shortOriginal.Payload)
        shortPayload[claim.Key] = claim.Value;

    var shortNow = DateTimeOffset.UtcNow;

    long shortExpiry =
        shortNow.AddSeconds(25).ToUnixTimeSeconds();

    shortPayload["iat"] =
        shortNow.ToUnixTimeSeconds();

    shortPayload["exp"] = shortExpiry;

    shortPayload["jti"] =
        Guid.NewGuid().ToString("D");

    if (shortPayload.ContainsKey("nbf"))
        shortPayload["nbf"] =
            shortNow.ToUnixTimeSeconds();

    string shortToken =
        new JwtSecurityTokenHandler().WriteToken(
            new JwtSecurityToken(
                new JwtHeader(
                    new SigningCredentials(
                        new SymmetricSecurityKey(
                            Convert.FromBase64String(signingKey)),
                        SecurityAlgorithms.HmacSha256)),
                shortPayload));

    await using var expiringSocket =
        await SignalRProbe.ConnectAsync(
            actualBaseUrl, shortToken);

    Check("FIN01 - Short-lived token can join before expiry",
        await expiringSocket.JoinAsync(connectionId));

    Check("FIN02 - Short-lived subscription initially valid",
        await expiringSocket.VerifyAsync(connectionId));

    int beforeExpiryRefresh =
        expiringSocket.RefreshCount;

    while (DateTimeOffset.UtcNow.ToUnixTimeSeconds()
        <= shortExpiry)
    {
        await Task.Delay(250);
    }

    Authenticate(actorId);

    var expiryReplay =
        await client.PostAsJsonAsync(
            "/api/v1/connect-me/chat/messages",
            messageBody);

    Check("FIN03 - Authorized replay succeeds after peer token expiry",
        expiryReplay.StatusCode ==
            HttpStatusCode.OK);

    Check("FIN04 - Expired connected session receives no refresh",
        !await expiringSocket.WaitForRefreshAsync(
            beforeExpiryRefresh, 1000));

    Check("FIN05 - Expired connected session cannot verify",
        !await expiringSocket.VerifyAsync(connectionId));

    Check("FIN06 - Expired connected session cannot rejoin",
        !await expiringSocket.JoinAsync(connectionId));

    Check("FIN07 - Other valid session remains authorized",
        await freshBuddySocket.VerifyAsync(connectionId));

    // Separate synthetic connection for concurrent testing.
    // The original two-message regression remains intact.

    var raceRequestResponse =
        await client.PostAsJsonAsync(
            "/api/v1/connect-me/requests",
            new { recipientId = outsiderId });

    Check("SEC11 - Independent race request created",
        raceRequestResponse.StatusCode ==
            HttpStatusCode.OK);

    var raceRequest =
        await Read<ConnectionRequestResponseDto>(
            raceRequestResponse);

    Authenticate(outsiderId);

    var raceAcceptResponse =
        await client.PostAsJsonAsync(
            $"/api/v1/connect-me/requests/{raceRequest.RequestId}/accept",
            new
            {
                expectedVersion = raceRequest.Version
            });

    Check("SEC12 - Independent race connection accepted",
        raceAcceptResponse.StatusCode ==
            HttpStatusCode.OK);

    var raceAccepted =
        await Read<AcceptConnectionRequestResponseDto>(
            raceAcceptResponse);

    Guid raceConnectionId =
        raceAccepted.ConnectionId;

    Check("SEC13 - Both race participants subscribed",
        await actorSocket.JoinAsync(
            raceConnectionId) &&
        await outsiderSocket.JoinAsync(
            raceConnectionId));

    await outsiderSocket.DrainAsync();

    using var raceActorClient = new HttpClient
    {
        BaseAddress = new Uri(actualBaseUrl),
        Timeout = TimeSpan.FromSeconds(30)
    };

    using var raceBlockClient = new HttpClient
    {
        BaseAddress = new Uri(actualBaseUrl),
        Timeout = TimeSpan.FromSeconds(30)
    };

    raceActorClient.DefaultRequestHeaders.Authorization =
        new AuthenticationHeaderValue(
            "Bearer", tokens[actorId]);

    raceBlockClient.DefaultRequestHeaders.Authorization =
        new AuthenticationHeaderValue(
            "Bearer", tokens[outsiderId]);

    Guid raceClientMessageId = Guid.NewGuid();

    var raceStart =
        new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);

    async Task<HttpResponseMessage> RaceSendAsync()
    {
        await raceStart.Task;

        return await raceActorClient.PostAsJsonAsync(
            "/api/v1/connect-me/chat/messages",
            new
            {
                connectionId = raceConnectionId,
                clientMessageId = raceClientMessageId,
                kind = "Text",
                text = "Synthetic concurrent message"
            });
    }

    async Task<HttpResponseMessage> RaceBlockAsync()
    {
        await raceStart.Task;

        return await raceBlockClient.PostAsJsonAsync(
            "/api/v1/connect-me/blocks",
            new { travelerId = actorId });
    }

    var raceSendTask = RaceSendAsync();
    var raceBlockTask = RaceBlockAsync();

    raceStart.SetResult(true);

    await Task.WhenAll(
        raceSendTask, raceBlockTask);

    using var raceSendResponse =
        await raceSendTask;

    using var raceBlockResponse =
        await raceBlockTask;

    Console.WriteLine(
        $"Concurrent send HTTP={(int)raceSendResponse.StatusCode}; " +
        $"block HTTP={(int)raceBlockResponse.StatusCode}");

    Check("SEC14 - Concurrent block committed",
        raceBlockResponse.StatusCode ==
            HttpStatusCode.NoContent);

    Check("SEC15 - Concurrent send has controlled outcome",
        raceSendResponse.StatusCode is
            HttpStatusCode.OK or
            HttpStatusCode.Forbidden or
            HttpStatusCode.BadRequest);

    await using (var raceScope =
        app.Services.CreateAsyncScope())
    {
        var raceDb = raceScope.ServiceProvider
            .GetRequiredService<AppDbContext>();

        int persistedRaceMessages =
            await raceDb.Messages.CountAsync(item =>
                item.ConnectionId == raceConnectionId);

        Check("SEC16 - Concurrent response agrees with SQL",
            persistedRaceMessages ==
                (raceSendResponse.IsSuccessStatusCode ? 1 : 0));

        Check("SEC17 - Directional block persisted",
            await raceDb.Blocks.AnyAsync(item =>
                item.BlockerId == outsiderId &&
                item.BlockedId == actorId));
    }

    // An event authorized before block commit may already
    // have been queued. Drain those in-flight events first.

    await outsiderSocket.DrainAsync();

    int afterRaceRefreshCount =
        outsiderSocket.RefreshCount;

    Guid forbiddenClientMessageId = Guid.NewGuid();

    var afterBlockSend =
        await raceActorClient.PostAsJsonAsync(
            "/api/v1/connect-me/chat/messages",
            new
            {
                connectionId = raceConnectionId,
                clientMessageId = forbiddenClientMessageId,
                kind = "Text",
                text = "Must not persist after block"
            });

    Check("SEC18 - Send after committed block rejected",
        afterBlockSend.StatusCode is
            HttpStatusCode.Forbidden or
            HttpStatusCode.BadRequest);

    Check("SEC19 - No refresh from post-block send",
        !await outsiderSocket.WaitForRefreshAsync(
            afterRaceRefreshCount, 1000));

    Check("SEC20 - Both blocked subscriptions invalid",
        !await actorSocket.VerifyAsync(
            raceConnectionId) &&
        !await outsiderSocket.VerifyAsync(
            raceConnectionId));

    Check("SEC21 - Blocked pair cannot resubscribe",
        !await actorSocket.JoinAsync(
            raceConnectionId) &&
        !await outsiderSocket.JoinAsync(
            raceConnectionId));

    await using (var finalRaceScope =
        app.Services.CreateAsyncScope())
    {
        var finalRaceDb =
            finalRaceScope.ServiceProvider
                .GetRequiredService<AppDbContext>();

        Check("SEC22 - Denied send leaves no SQL message",
            !await finalRaceDb.Messages.AnyAsync(item =>
                item.ConnectionId == raceConnectionId &&
                item.ClientMessageId ==
                    forbiddenClientMessageId));
    }

    int completedRaceRounds = 0;
    bool allRaceResponsesValid = true;
    bool allRaceSqlValid = true;
    bool allPostBlockRefreshesDenied = true;
    bool allPostBlockSubscriptionsDenied = true;

    for (int round = 0; round < 5; round++)
    {
        var stressUnblock =
            await raceBlockClient.DeleteAsync(
                $"/api/v1/connect-me/blocks/{actorId}");

        if (stressUnblock.StatusCode !=
            HttpStatusCode.NoContent)
        {
            throw new InvalidOperationException(
                "Stress fixture unblock failed.");
        }

        if (!await actorSocket.JoinAsync(raceConnectionId) ||
            !await outsiderSocket.JoinAsync(raceConnectionId))
        {
            throw new InvalidOperationException(
                "Stress fixture subscription failed.");
        }

        await outsiderSocket.DrainAsync();

        Guid stressMessageId = Guid.NewGuid();

        var startStress =
            new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);

        async Task<HttpResponseMessage> StressSendAsync()
        {
            await startStress.Task;

            return await raceActorClient.PostAsJsonAsync(
                "/api/v1/connect-me/chat/messages",
                new
                {
                    connectionId = raceConnectionId,
                    clientMessageId = stressMessageId,
                    kind = "Text",
                    text = "Synthetic repeated race"
                });
        }

        async Task<HttpResponseMessage> StressBlockAsync()
        {
            await startStress.Task;

            return await raceBlockClient.PostAsJsonAsync(
                "/api/v1/connect-me/blocks",
                new { travelerId = actorId });
        }

        var stressSendTask = StressSendAsync();
        var stressBlockTask = StressBlockAsync();

        startStress.SetResult(true);

        await Task.WhenAll(
            stressSendTask, stressBlockTask);

        using var stressSend = await stressSendTask;
        using var stressBlock = await stressBlockTask;

        allRaceResponsesValid &=
            stressBlock.StatusCode ==
                HttpStatusCode.NoContent &&
            stressSend.StatusCode is
                HttpStatusCode.OK or
                HttpStatusCode.Forbidden or
                HttpStatusCode.BadRequest;

        await using (var stressScope =
            app.Services.CreateAsyncScope())
        {
            var stressDb =
                stressScope.ServiceProvider
                    .GetRequiredService<AppDbContext>();

            int messageCount =
                await stressDb.Messages.CountAsync(item =>
                    item.ConnectionId == raceConnectionId &&
                    item.ClientMessageId == stressMessageId);

            allRaceSqlValid &=
                messageCount ==
                    (stressSend.IsSuccessStatusCode ? 1 : 0);

            allRaceSqlValid &=
                await stressDb.Blocks.AnyAsync(item =>
                    item.BlockerId == outsiderId &&
                    item.BlockedId == actorId);
        }

        await outsiderSocket.DrainAsync();

        int beforeDenied =
            outsiderSocket.RefreshCount;

        Guid deniedStressId = Guid.NewGuid();

        var stressDenied =
            await raceActorClient.PostAsJsonAsync(
                "/api/v1/connect-me/chat/messages",
                new
                {
                    connectionId = raceConnectionId,
                    clientMessageId = deniedStressId,
                    kind = "Text",
                    text = "Denied after repeated block"
                });

        allPostBlockRefreshesDenied &=
            stressDenied.StatusCode is
                HttpStatusCode.Forbidden or
                HttpStatusCode.BadRequest;

        allPostBlockRefreshesDenied &=
            !await outsiderSocket.WaitForRefreshAsync(
                beforeDenied, 500);

        await using (var deniedScope =
            app.Services.CreateAsyncScope())
        {
            var deniedDb =
                deniedScope.ServiceProvider
                    .GetRequiredService<AppDbContext>();

            allRaceSqlValid &=
                !await deniedDb.Messages.AnyAsync(item =>
                    item.ConnectionId == raceConnectionId &&
                    item.ClientMessageId == deniedStressId);
        }

        allPostBlockSubscriptionsDenied &=
            !await actorSocket.VerifyAsync(raceConnectionId);

        allPostBlockSubscriptionsDenied &=
            !await outsiderSocket.VerifyAsync(raceConnectionId);

        completedRaceRounds++;

        Console.WriteLine(
            $"Stress round {round + 1}: " +
            $"send={(int)stressSend.StatusCode}, " +
            $"block={(int)stressBlock.StatusCode}");
    }

    Check("FIN08 - Five additional concurrent rounds executed",
        completedRaceRounds == 5);

    Check("FIN09 - All repeated race responses controlled",
        allRaceResponsesValid);

    Check("FIN10 - All repeated race outcomes match SQL",
        allRaceSqlValid);

    Check("FIN11 - No refresh from repeated post-block sends",
        allPostBlockRefreshesDenied);

    Check("FIN12 - Repeated blocking revokes subscriptions",
        allPostBlockSubscriptionsDenied);

    Check("SEC23 - Unrelated conversation remains usable",
        await actorSocket.VerifyAsync(connectionId) &&
        await freshBuddySocket.VerifyAsync(connectionId));

    Authenticate(actorId);

    // Isolated synthetic fixture only.
    // Run after existing expiry and session-revocation checks,
    // while the original conversation is still active.

    Check("ELG01 - Actor subscription initially valid",
        await actorSocket.VerifyAsync(connectionId));

    Check("ELG02 - Buddy subscription initially valid",
        await freshBuddySocket.VerifyAsync(connectionId));

    async Task SetSyntheticVerificationAsync(
        Guid userId,
        bool verified)
    {
        if (userId != actorId && userId != buddyId)
            throw new InvalidOperationException(
                "Unexpected verification fixture identity.");

        await using var verificationScope =
            app.Services.CreateAsyncScope();

        var verificationDb =
            verificationScope.ServiceProvider
                .GetRequiredService<AppDbContext>();

        int affected =
            await verificationDb.Users
                .Where(item => item.UserId == userId)
                .ExecuteUpdateAsync(setters =>
                    setters.SetProperty(
                        item => item.IsEmailVerified,
                        verified));

        if (affected != 1)
            throw new InvalidOperationException(
                "Synthetic verification update failed.");
    }

    await SetSyntheticVerificationAsync(
        buddyId, false);

    try
    {
        Check("ELG03 - Verified actor cannot retain unverified peer subscription",
            !await actorSocket.VerifyAsync(connectionId));

        Check("ELG04 - Verified actor cannot join unverified peer conversation",
            !await actorSocket.JoinAsync(connectionId));

        Check("ELG05 - Unverified buddy cannot retain own subscription",
            !await freshBuddySocket.VerifyAsync(connectionId));

        Check("ELG06 - Unverified buddy cannot join conversation",
            !await freshBuddySocket.JoinAsync(connectionId));
    }
    finally
    {
        await SetSyntheticVerificationAsync(
            buddyId, true);
    }

    Check("ELG07 - Actor subscription is not automatically restored",
        !await actorSocket.VerifyAsync(connectionId));

    Check("ELG08 - Actor can explicitly rejoin after restoration",
        await actorSocket.JoinAsync(connectionId));

    Check("ELG09 - Buddy can explicitly rejoin after restoration",
        await freshBuddySocket.JoinAsync(connectionId));

    // Test the opposite participant.
    await SetSyntheticVerificationAsync(
        actorId, false);

    try
    {
        Check("ELG10 - Verified buddy cannot retain unverified actor subscription",
            !await freshBuddySocket.VerifyAsync(connectionId));

        Check("ELG11 - Verified buddy cannot join unverified actor conversation",
            !await freshBuddySocket.JoinAsync(connectionId));

        Check("ELG12 - Unverified actor cannot retain own subscription",
            !await actorSocket.VerifyAsync(connectionId));

        Check("ELG13 - Unverified actor cannot join conversation",
            !await actorSocket.JoinAsync(connectionId));
    }
    finally
    {
        await SetSyntheticVerificationAsync(
            actorId, true);
    }

    Check("ELG14 - Buddy subscription is not automatically restored",
        !await freshBuddySocket.VerifyAsync(connectionId));

    Check("ELG15 - Both restored participants can explicitly rejoin",
        await actorSocket.JoinAsync(connectionId) &&
        await freshBuddySocket.JoinAsync(connectionId));

    await actorSocket.DrainAsync();
    await freshBuddySocket.DrainAsync();

    int eligibilityActorRefresh =
        actorSocket.RefreshCount;

    int eligibilityBuddyRefresh =
        freshBuddySocket.RefreshCount;

    Authenticate(actorId);

    var eligibilityReplay =
        await client.PostAsJsonAsync(
            "/api/v1/connect-me/chat/messages",
            messageBody);

    Check("ELG16 - Authorized replay remains functional",
        eligibilityReplay.StatusCode ==
            HttpStatusCode.OK);

    Check("ELG17 - Restored actor receives refresh",
        await actorSocket.WaitForRefreshAsync(
            eligibilityActorRefresh));

    Check("ELG18 - Restored buddy receives refresh",
        await freshBuddySocket.WaitForRefreshAsync(
            eligibilityBuddyRefresh));

    Authenticate(actorId);

    var disconnect = await client.PostAsync(
        $"/api/v1/connect-me/connections/{connectionId}/disconnect",
        null);

    Expect("API46 - Authorized disconnect",
        disconnect, HttpStatusCode.NoContent);

    Check("SR45 - Disconnect revokes actor subscription",
        !await actorSocket.VerifyAsync(connectionId));

    Check("SR46 - Disconnect revokes buddy subscription",
        !await buddySocket.VerifyAsync(connectionId));

    Check("SR47 - Disconnect revokes reconnected session",
        !await reconnectedSocket.VerifyAsync(connectionId));

    Check("SR48 - Disconnected relationship cannot rejoin",
        !await actorSocket.JoinAsync(connectionId) &&
        !await reconnectedSocket.JoinAsync(connectionId));

    Check("ADV21 - Fresh session revoked after disconnect",
        !await freshBuddySocket.VerifyAsync(
            connectionId));

    Check("ADV22 - Fresh session cannot rejoin disconnected chat",
        !await freshBuddySocket.JoinAsync(
            connectionId));

    var disconnectedHistory =
        await client.GetAsync(historyRoute);

    Check("API47 - Disconnected history retained",
        disconnectedHistory.StatusCode == HttpStatusCode.OK &&
        (await Read<MessageHistoryPageDto>(
            disconnectedHistory)).Messages.Count == 2);

    // Verify committed SQL state independently of HTTP DTOs.

    await using (var scope =
        app.Services.CreateAsyncScope())
    {
        var db = scope.ServiceProvider
            .GetRequiredService<AppDbContext>();

        Check("API48 - SQL message persistence",
            await db.Messages.CountAsync(item =>
                item.ConnectionId == connectionId) == 2);

        Check("API49 - SQL disconnected state",
            await db.Connections.AnyAsync(item =>
                item.ConnectionId == connectionId &&
                item.Status == "Disconnected"));

        Check("API50 - SQL evidence report persistence",
            await db.Reports.AnyAsync(item =>
                item.ReportId == report.ReportId &&
                item.ReporterId == buddyId &&
                item.ReportedUserId == actorId &&
                item.MessageId == message.MessageId &&
                item.Status == "Open"));
    }
    Authenticate(outsiderId);

    var outsiderChanges = await client.GetAsync(
        $"/api/v1/connect-me/chat/connections/{connectionId}/changes");

    Expect("API51 - Outsider change feed denied",
        outsiderChanges, HttpStatusCode.Forbidden);

    var outsiderReceipt = await client.PostAsJsonAsync(
        "/api/v1/connect-me/chat/receipts/delivered",
        new { messageId = message.MessageId });

    Expect("API52 - Outsider receipt denied",
        outsiderReceipt, HttpStatusCode.Forbidden);

    var outsiderDelete = await client.PostAsJsonAsync(
        $"/api/v1/connect-me/chat/messages/{message.MessageId}/delete-for-me",
        new { operationId = Guid.NewGuid() });

    Expect("API53 - Outsider personal mutation denied",
        outsiderDelete, HttpStatusCode.Forbidden);

    string deniedPayload =
        await outsiderHistory.Content.ReadAsStringAsync();

    Check("API54 - Private message text not disclosed",
        !deniedPayload.Contains(
            message.Text!,
            StringComparison.Ordinal) &&
        !deniedPayload.Contains(
            message.MessageId.ToString(),
            StringComparison.OrdinalIgnoreCase));

    Authenticate(buddyId);

    var participantHistory =
        await client.GetAsync(historyRoute);

    var historyJson =
        await participantHistory.Content.ReadAsStringAsync();

    Check("API55 - Internal storage metadata not exposed",
        participantHistory.StatusCode == HttpStatusCode.OK &&
        !historyJson.Contains(
            "\"storageKey\"",
            StringComparison.OrdinalIgnoreCase) &&
        !historyJson.Contains(
            "\"storagePath\"",
            StringComparison.OrdinalIgnoreCase) &&
        !historyJson.Contains(
            "\"passwordHash\"",
            StringComparison.OrdinalIgnoreCase) &&
        !historyJson.Contains(
            "\"tokenHash\"",
            StringComparison.OrdinalIgnoreCase));

    Guid restrictionId = Guid.NewGuid();

    await using (var restrictionScope =
        app.Services.CreateAsyncScope())
    {
        var restrictionDb = restrictionScope.ServiceProvider
            .GetRequiredService<AppDbContext>();

        var restrictionExecutor =
            new ConnectMeTransactionExecutor(restrictionDb);

        await restrictionExecutor.ExecuteAsync(ct =>
        {
            restrictionDb.AccountRestrictions.Add(
                new AccountRestriction
                {
                    RestrictionId = restrictionId,
                    UserId = actorId,
                    AdminUserId = adminId,
                    Reason =
                        "Synthetic shared HTTP restriction",
                    CreatedAt = DateTimeOffset.UtcNow
                });

            return Task.FromResult(true);
        });
    }

    Authenticate(actorId);

    var restrictedDiscovery =
        await client.GetAsync(
            "/api/v1/connect-me/travelers");

    Check("API56 - Restricted discovery denied",
        restrictedDiscovery.StatusCode is
            HttpStatusCode.Unauthorized or
            HttpStatusCode.Forbidden);

    var restrictedHistory =
        await client.GetAsync(historyRoute);

    Check("API57 - Restricted historical access denied",
        restrictedHistory.StatusCode is
            HttpStatusCode.Unauthorized or
            HttpStatusCode.Forbidden);

    var restrictedInbox = await client.GetAsync(
        "/api/v1/connect-me/chat/inbox");

    Check("API58 - Restricted inbox denied",
        restrictedInbox.StatusCode is
            HttpStatusCode.Unauthorized or
            HttpStatusCode.Forbidden);

    var restrictedReport = await client.PostAsJsonAsync(
        "/api/v1/connect-me/reports",
        new
        {
            travelerId = buddyId,
            category = "Harassment"
        });

    Check("API59 - Restricted report mutation denied",
        restrictedReport.StatusCode is
            HttpStatusCode.Unauthorized or
            HttpStatusCode.Forbidden);

    Authenticate(buddyId);

    var permittedHistory =
        await client.GetAsync(historyRoute);

    Check("API60 - Other participant retains history",
        permittedHistory.StatusCode == HttpStatusCode.OK &&
        (await Read<MessageHistoryPageDto>(
            permittedHistory)).Messages.Count == 2);

    await using (var verificationScope =
        app.Services.CreateAsyncScope())
    {
        var verificationDb = verificationScope.ServiceProvider
            .GetRequiredService<AppDbContext>();

        Check("API61 - Unauthorized mutations did not persist",
            await verificationDb.Messages.CountAsync(item =>
                item.ConnectionId == connectionId) == 2 &&
            await verificationDb.Reports.CountAsync(item =>
                fixtureIds.Contains(item.ReporterId)) == 1 &&
            !await verificationDb.MessageVisibilities.AnyAsync(
                item => item.UserId == outsiderId));
    }

    client.DefaultRequestHeaders.Authorization = null;

    var healthAfter = await client.GetAsync("/api/health");

    Expect("API62 - Existing health endpoint preserved",
        healthAfter, HttpStatusCode.OK);

    Check("SR49 - Existing restricted session cannot join",
        !await actorSocket.JoinAsync(connectionId));

    await using (var revokeScope =
        app.Services.CreateAsyncScope())
    {
        var revokeDb = revokeScope.ServiceProvider
            .GetRequiredService<AppDbContext>();

        await revokeDb.Set<RefreshSession>()
            .Where(item =>
                item.UserId == outsiderId &&
                item.TokenFamilyId == families[outsiderId])
            .ExecuteUpdateAsync(setters =>
                setters.SetProperty(
                    item => item.RevokedAt,
                    DateTime.UtcNow));
    }

    Check("SR50 - Revoked session negotiate rejected",
        await NegotiateAsync(tokens[outsiderId]) ==
            HttpStatusCode.Unauthorized);

    Check("SR51 - Revoked live session cannot join",
        !await outsiderSocket.JoinAsync(connectionId));

    Check("SR52 - All observed refresh payloads contain no private data",
        actorSocket.PayloadSafe &&
        buddySocket.PayloadSafe &&
        buddySecondDevice.PayloadSafe &&
        reconnectedSocket.PayloadSafe &&
        outsiderSocket.PayloadSafe);

    using (var disabledHost = new Process())
    {
        const int disabledPort = 5094;

        var portGuard =
            new System.Net.Sockets.TcpListener(
                IPAddress.Loopback, disabledPort);

        try
        {
            portGuard.Start();
        }
        finally
        {
            portGuard.Stop();
        }

        string disabledUrl =
            $"http://127.0.0.1:{disabledPort}";

        disabledHost.StartInfo = new ProcessStartInfo
        {
            FileName = dotnetPath,
            WorkingDirectory = backendRoot,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        disabledHost.StartInfo.ArgumentList.Add(backendDll);
        disabledHost.StartInfo.ArgumentList.Add("--urls");
        disabledHost.StartInfo.ArgumentList.Add(disabledUrl);

        foreach (var variable in sharedHost.StartInfo.Environment)
        {
            disabledHost.StartInfo.Environment[
                variable.Key] = variable.Value;
        }

        disabledHost.StartInfo.Environment[
            "ConnectMe__SignalR__Enabled"] = "false";

        bool disabledStarted = false;

        try
        {
            if (!disabledHost.Start())
                throw new InvalidOperationException(
                    "Disabled hub host startup failed.");

            disabledStarted = true;

            using var disabledClient =
                new HttpClient(
                    new HttpClientHandler
                    {
                        UseCookies = false,
                        AllowAutoRedirect = false
                    })
                {
                    BaseAddress = new Uri(disabledUrl),
                    Timeout = TimeSpan.FromSeconds(10)
                };

            bool disabledReady = false;

            for (int attempt = 0; attempt < 60; attempt++)
            {
                if (disabledHost.HasExited)
                    throw new InvalidOperationException(
                        "Disabled test host exited.");

                try
                {
                    using var health =
                        await disabledClient.GetAsync(
                            "/api/health");

                    if (health.StatusCode ==
                        HttpStatusCode.OK)
                    {
                        disabledReady = true;
                        break;
                    }
                }
                catch (HttpRequestException)
                {
                }

                await Task.Delay(500);
            }

            Check("FIN13 - Disabled SignalR host is healthy",
                disabledReady);

            var disabledAnonymous =
                await disabledClient.PostAsync(
                    "/hubs/chat/negotiate?negotiateVersion=1",
                    null);

            Check("FIN14 - Disabled hub anonymous endpoint absent",
                disabledAnonymous.StatusCode ==
                    HttpStatusCode.NotFound);

            disabledClient.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue(
                    "Bearer", tokens[buddyId]);

            var disabledAuthenticated =
                await disabledClient.PostAsync(
                    "/hubs/chat/negotiate?negotiateVersion=1",
                    null);

            Check("FIN15 - Disabled hub authenticated endpoint absent",
                disabledAuthenticated.StatusCode ==
                    HttpStatusCode.NotFound);

            var disabledRest =
                await disabledClient.GetAsync(
                    "/api/v1/connect-me/travelers");

            Check("FIN16 - REST works with SignalR disabled",
                disabledRest.StatusCode ==
                    HttpStatusCode.OK);
        }
        finally
        {
            if (disabledStarted)
            {
                if (!disabledHost.HasExited)
                    disabledHost.Kill(entireProcessTree: true);

                await disabledHost.WaitForExitAsync();

                Console.WriteLine(
                    "Disabled SignalR test host: STOPPED");
            }
        }
    }

    // All attachment tests use synthetic SQL metadata only.
    // No physical file, storage provider or public URL is created.

    // Re-enable only the synthetic race connection's block.
    using var attachmentSender = new HttpClient
    {
        BaseAddress = new Uri(actualBaseUrl),
        Timeout = TimeSpan.FromSeconds(30)
    };

    using var attachmentRecipient = new HttpClient
    {
        BaseAddress = new Uri(actualBaseUrl),
        Timeout = TimeSpan.FromSeconds(30)
    };

    attachmentSender.DefaultRequestHeaders.Authorization =
        new AuthenticationHeaderValue(
            "Bearer", tokens[buddyId]);

    attachmentRecipient.DefaultRequestHeaders.Authorization =
        new AuthenticationHeaderValue(
            "Bearer", tokens[outsiderId]);

    // The outsider session was revoked by the earlier regression.
    // Restore only that synthetic fixture for the new scenarios.
    await using (var attachmentSetupScope =
        app.Services.CreateAsyncScope())
    {
        var setupDb = attachmentSetupScope.ServiceProvider
            .GetRequiredService<AppDbContext>();

        int restored =
            await setupDb.Set<RefreshSession>()
                .Where(item =>
                    item.UserId == outsiderId &&
                    item.TokenFamilyId == families[outsiderId])
                .ExecuteUpdateAsync(setters =>
                    setters.SetProperty(
                        item => item.RevokedAt,
                        (DateTime?)null));

        Check("ATT01 - Synthetic recipient session restored",
            restored == 1);
    }

    // Create a separate buddy/outsider conversation.
    // Existing actor restrictions and original message counts
    // remain unchanged.

    var attachmentRequestResponse =
        await attachmentSender.PostAsJsonAsync(
            "/api/v1/connect-me/requests",
            new { recipientId = outsiderId });

    Check("ATT02 - Independent attachment request created",
        attachmentRequestResponse.StatusCode ==
            HttpStatusCode.OK);

    var attachmentRequest =
        await Read<ConnectionRequestResponseDto>(
            attachmentRequestResponse);

    var attachmentAcceptResponse =
        await attachmentRecipient.PostAsJsonAsync(
            $"/api/v1/connect-me/requests/{attachmentRequest.RequestId}/accept",
            new
            {
                expectedVersion =
                    attachmentRequest.Version
            });

    Check("ATT03 - Independent attachment conversation accepted",
        attachmentAcceptResponse.StatusCode ==
            HttpStatusCode.OK);

    var attachmentAccepted =
        await Read<AcceptConnectionRequestResponseDto>(
            attachmentAcceptResponse);

    Guid attachmentConnectionId =
        attachmentAccepted.ConnectionId;

    string attachmentHistoryRoute =
        $"/api/v1/connect-me/chat/connections/{attachmentConnectionId}/messages";

    Guid imageId = Guid.NewGuid();
    Guid pdfId = Guid.NewGuid();
    Guid pendingId = Guid.NewGuid();
    Guid rejectedId = Guid.NewGuid();
    Guid revokedId = Guid.NewGuid();
    Guid foreignOwnerId = Guid.NewGuid();
    Guid foreignConnectionId = Guid.NewGuid();
    Guid unassignedId = Guid.NewGuid();

    string privateStorageMarker =
        "PRIVATE-SYNTHETIC-" +
        Guid.NewGuid().ToString("N");

    Attachment NewFixtureAttachment(
        Guid id,
        Guid uploader,
        Guid conversation,
        string mime,
        string status,
        bool revoked = false)
    {
        var created = DateTimeOffset.UtcNow;

        return new Attachment
        {
            AttachmentId = id,
            UploaderId = uploader,
            ConnectionId = conversation,
            StorageKey =
                privateStorageMarker + "/" +
                id.ToString("N"),
            OriginalName =
                mime == "application/pdf"
                    ? "synthetic.pdf"
                    : "synthetic.png",
            MimeType = mime,
            SizeBytes = 128,
            Status = status,
            CreatedAt = created,
            RevokedAt = revoked ? created : null
        };
    }

    var attachmentFixtureIds = new[]
    {
        imageId,
        pdfId,
        pendingId,
        rejectedId,
        revokedId,
        foreignOwnerId,
        foreignConnectionId,
        unassignedId
    };

    await using (var metadataScope =
        app.Services.CreateAsyncScope())
    {
        var metadataDb =
            metadataScope.ServiceProvider
                .GetRequiredService<AppDbContext>();

        metadataDb.Attachments.AddRange(
            NewFixtureAttachment(
                imageId, buddyId,
                attachmentConnectionId,
                "image/png", "Ready"),

            NewFixtureAttachment(
                pdfId, buddyId,
                attachmentConnectionId,
                "application/pdf", "Ready"),

            NewFixtureAttachment(
                pendingId, buddyId,
                attachmentConnectionId,
                "image/png", "Pending"),

            NewFixtureAttachment(
                rejectedId, buddyId,
                attachmentConnectionId,
                "image/png", "Rejected"),

            NewFixtureAttachment(
                revokedId, buddyId,
                attachmentConnectionId,
                "image/png", "Ready", true),

            NewFixtureAttachment(
                foreignOwnerId, outsiderId,
                attachmentConnectionId,
                "image/png", "Ready"),

            NewFixtureAttachment(
                foreignConnectionId, buddyId,
                connectionId,
                "image/png", "Ready"),

            NewFixtureAttachment(
                unassignedId, buddyId,
                attachmentConnectionId,
                "image/png", "Ready"));

        await metadataDb.SaveChangesAsync();

        Check("ATT04 - Eight synthetic metadata rows persisted",
            await metadataDb.Attachments.CountAsync(
                item => attachmentFixtureIds.Contains(
                    item.AttachmentId)) == 8);

        var metadataRepository =
            new Solo_Mate_backend.Repositories.ConnectMe
                .ConnectMeAttachmentRepository(metadataDb);

        Check("ATT05 - Unassigned attachment not accessible",
            !await metadataRepository.CanAccessAttachmentAsync(
                unassignedId, buddyId));
    }

    async Task<HttpResponseMessage> SendAttachmentAsync(
        Guid attachmentId,
        string kind,
        Guid clientId)
    {
        return await attachmentSender.PostAsJsonAsync(
            "/api/v1/connect-me/chat/messages",
            new
            {
                connectionId = attachmentConnectionId,
                clientMessageId = clientId,
                kind,
                attachmentIds = new[] { attachmentId }
            });
    }

    bool PayloadContainsNoStorageMetadata(string json)
    {
        return !json.Contains(
                   privateStorageMarker,
                   StringComparison.Ordinal) &&
               !json.Contains(
                   "\"storageKey\"",
                   StringComparison.OrdinalIgnoreCase) &&
               !json.Contains(
                   "\"storagePath\"",
                   StringComparison.OrdinalIgnoreCase);
    }

    var imageResponse =
        await SendAttachmentAsync(
            imageId, "Image", Guid.NewGuid());

    Check("ATT06 - Ready owned image accepted",
        imageResponse.StatusCode ==
            HttpStatusCode.OK);

    string imageJson =
        await imageResponse.Content.ReadAsStringAsync();

    var imageMessage =
        await Read<MessageResponseDto>(
            imageResponse);

    Check("ATT07 - Image metadata returned correctly",
        imageMessage.Kind == "Image" &&
        imageMessage.Attachments.Count == 1 &&
        imageMessage.Attachments[0].AttachmentId ==
            imageId &&
        imageMessage.Attachments[0].MimeType ==
            "image/png");

    Check("ATT08 - Image response hides storage metadata",
        PayloadContainsNoStorageMetadata(imageJson));

    var pdfResponse =
        await SendAttachmentAsync(
            pdfId, "Pdf", Guid.NewGuid());

    Check("ATT09 - Ready owned PDF accepted",
        pdfResponse.StatusCode ==
            HttpStatusCode.OK);

    var pdfMessage =
        await Read<MessageResponseDto>(
            pdfResponse);

    Check("ATT10 - PDF metadata and sequence valid",
        pdfMessage.Kind == "Pdf" &&
        pdfMessage.Attachments.Count == 1 &&
        pdfMessage.Attachments[0].AttachmentId ==
            pdfId &&
        pdfMessage.Sequence ==
            imageMessage.Sequence + 1);

    Check("ATT11 - PDF response hides storage metadata",
        PayloadContainsNoStorageMetadata(
            await pdfResponse.Content.ReadAsStringAsync()));

    var metadataRejects = new[]
    {
        (
            Name: "ATT12 - Pending attachment rejected",
            Id: pendingId,
            Kind: "Image"
        ),
        (
            Name: "ATT13 - Rejected attachment unavailable",
            Id: rejectedId,
            Kind: "Image"
        ),
        (
            Name: "ATT14 - Revoked attachment rejected",
            Id: revokedId,
            Kind: "Image"
        ),
        (
            Name: "ATT15 - Other uploader attachment rejected",
            Id: foreignOwnerId,
            Kind: "Image"
        ),
        (
            Name: "ATT16 - Other conversation attachment rejected",
            Id: foreignConnectionId,
            Kind: "Image"
        ),
        (
            Name: "ATT17 - MIME type mismatch rejected",
            Id: unassignedId,
            Kind: "Pdf"
        ),
        (
            Name: "ATT18 - Already assigned attachment rejected",
            Id: imageId,
            Kind: "Image"
        ),
        (
            Name: "ATT19 - Unknown attachment rejected",
            Id: Guid.NewGuid(),
            Kind: "Image"
        )
    };

    var deniedAttachmentClientIds =
        new List<Guid>();

    foreach (var denied in metadataRejects)
    {
        Guid deniedId = Guid.NewGuid();

        deniedAttachmentClientIds.Add(deniedId);

        using var deniedResponse =
            await SendAttachmentAsync(
                denied.Id,
                denied.Kind,
                deniedId);

        Check(denied.Name,
            deniedResponse.StatusCode is
                HttpStatusCode.BadRequest or
                HttpStatusCode.Forbidden);
    }

    var duplicateAttachmentResponse =
        await attachmentSender.PostAsJsonAsync(
            "/api/v1/connect-me/chat/messages",
            new
            {
                connectionId = attachmentConnectionId,
                clientMessageId = Guid.NewGuid(),
                kind = "Image",
                attachmentIds =
                    new[] { unassignedId, unassignedId }
            });

    Check("ATT20 - Duplicate attachment identifiers rejected",
        duplicateAttachmentResponse.StatusCode ==
            HttpStatusCode.BadRequest);

    var recipientAttachmentHistory =
        await attachmentRecipient.GetAsync(
            attachmentHistoryRoute);

    var attachmentHistoryPage =
        await Read<MessageHistoryPageDto>(
            recipientAttachmentHistory);

    Check("ATT21 - Recipient reads both attachment messages",
        recipientAttachmentHistory.StatusCode ==
            HttpStatusCode.OK &&
        attachmentHistoryPage.Messages.Any(item =>
            item.MessageId == imageMessage.MessageId &&
            item.Attachments.Any(a =>
                a.AttachmentId == imageId)) &&
        attachmentHistoryPage.Messages.Any(item =>
            item.MessageId == pdfMessage.MessageId &&
            item.Attachments.Any(a =>
                a.AttachmentId == pdfId)));

    Check("ATT22 - History hides storage metadata",
        PayloadContainsNoStorageMetadata(
            await recipientAttachmentHistory.Content
                .ReadAsStringAsync()));

    await using (var authorizationScope =
        app.Services.CreateAsyncScope())
    {
        var authorizationDb =
            authorizationScope.ServiceProvider
                .GetRequiredService<AppDbContext>();

        var attachmentRepository =
            new Solo_Mate_backend.Repositories.ConnectMe
                .ConnectMeAttachmentRepository(
                    authorizationDb);

        Check("ATT23 - Sender historical attachment access allowed",
            await attachmentRepository.CanAccessAttachmentAsync(
                imageId, buddyId));

        Check("ATT24 - Recipient historical attachment access allowed",
            await attachmentRepository.CanAccessAttachmentAsync(
                pdfId, outsiderId));

        Check("ATT25 - Nonparticipant attachment access denied",
            !await attachmentRepository.CanAccessAttachmentAsync(
                imageId, actorId) &&
            !await attachmentRepository.CanAccessAttachmentAsync(
                imageId, adminId));

        Check("ATT26 - Invalid attachment mutations did not persist",
            !await authorizationDb.Messages.AnyAsync(
                item => deniedAttachmentClientIds.Contains(
                    item.ClientMessageId)));

        Check("ATT27 - Attachments atomically assigned",
            await authorizationDb.Attachments.AnyAsync(
                item => item.AttachmentId == imageId &&
                        item.MessageId == imageMessage.MessageId) &&
            await authorizationDb.Attachments.AnyAsync(
                item => item.AttachmentId == pdfId &&
                        item.MessageId == pdfMessage.MessageId));

        Check("ATT28 - Invalid attempts did not allocate messages",
            await authorizationDb.Messages.CountAsync(
                item => item.ConnectionId ==
                    attachmentConnectionId) == 2);
    }

    // Concurrent duplicate-send verification.
    // Both requests use the exact same actor/client ID/payload.

    Guid duplicateSendId = Guid.NewGuid();

    var duplicateSendBody = new
    {
        connectionId = attachmentConnectionId,
        clientMessageId = duplicateSendId,
        kind = "Text",
        text = "Synthetic concurrent duplicate"
    };

    var duplicateStart =
        new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);

    async Task<HttpResponseMessage> DuplicateSendAsync()
    {
        await duplicateStart.Task;

        return await attachmentSender.PostAsJsonAsync(
            "/api/v1/connect-me/chat/messages",
            duplicateSendBody);
    }

    var duplicateFirstTask = DuplicateSendAsync();
    var duplicateSecondTask = DuplicateSendAsync();

    duplicateStart.SetResult(true);

    await Task.WhenAll(
        duplicateFirstTask,
        duplicateSecondTask);

    using var duplicateFirst =
        await duplicateFirstTask;

    using var duplicateSecond =
        await duplicateSecondTask;

    Check("CON01 - Concurrent equivalent requests succeed",
        duplicateFirst.StatusCode == HttpStatusCode.OK &&
        duplicateSecond.StatusCode == HttpStatusCode.OK);

    var duplicateFirstMessage =
        await Read<MessageResponseDto>(
            duplicateFirst);

    var duplicateSecondMessage =
        await Read<MessageResponseDto>(
            duplicateSecond);

    Check("CON02 - Concurrent requests return one message identity",
        duplicateFirstMessage.MessageId ==
            duplicateSecondMessage.MessageId &&
        duplicateFirstMessage.Sequence ==
            duplicateSecondMessage.Sequence);

    var conflictingReplayResponse =
        await attachmentSender.PostAsJsonAsync(
            "/api/v1/connect-me/chat/messages",
            new
            {
                connectionId = attachmentConnectionId,
                clientMessageId = duplicateSendId,
                kind = "Text",
                text = "Different synthetic payload"
            });

    Check("CON03 - Different payload with reused ID conflicts",
        conflictingReplayResponse.StatusCode ==
            HttpStatusCode.Conflict);

    await using (var duplicateSqlScope =
        app.Services.CreateAsyncScope())
    {
        var duplicateSqlDb =
            duplicateSqlScope.ServiceProvider
                .GetRequiredService<AppDbContext>();

        Check("CON04 - Exactly one duplicate-send row persisted",
            await duplicateSqlDb.Messages.CountAsync(
                item =>
                    item.ConnectionId ==
                        attachmentConnectionId &&
                    item.ClientMessageId ==
                        duplicateSendId) == 1);

        Check("CON05 - Duplicate send creates one change event",
            await duplicateSqlDb.ChangeFeeds.CountAsync(
                item =>
                    item.ConnectionId ==
                        attachmentConnectionId &&
                    item.MessageId ==
                        duplicateFirstMessage.MessageId) == 1);
    }

    // Both edit requests intentionally use the same rowversion.
    Guid editableMessageId =
        duplicateFirstMessage.MessageId;

    byte[] competingVersion =
        duplicateFirstMessage.Version;

    var editStart =
        new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);

    async Task<HttpResponseMessage> CompetingEditAsync(
        string content)
    {
        await editStart.Task;

        return await attachmentSender.PutAsJsonAsync(
            $"/api/v1/connect-me/chat/messages/{editableMessageId}",
            new
            {
                content,
                expectedVersion =
                    competingVersion
            });
    }

    var firstEditTask =
        CompetingEditAsync("Synthetic edit A");

    var secondEditTask =
        CompetingEditAsync("Synthetic edit B");

    editStart.SetResult(true);

    await Task.WhenAll(
        firstEditTask,
        secondEditTask);

    using var firstEdit =
        await firstEditTask;

    using var secondEdit =
        await secondEditTask;

    Check("CON06 - One concurrent edit succeeds",
        new[]
        {
            firstEdit.StatusCode,
            secondEdit.StatusCode
        }.Count(status =>
            status == HttpStatusCode.OK) == 1);

    Check("CON07 - One stale concurrent edit conflicts",
        new[]
        {
            firstEdit.StatusCode,
            secondEdit.StatusCode
        }.Count(status =>
            status == HttpStatusCode.Conflict) == 1);

    var winningEdit =
        await Read<MessageResponseDto>(
            firstEdit.IsSuccessStatusCode
                ? firstEdit
                : secondEdit);

    Check("CON08 - Winning edit returns new rowversion",
        winningEdit.Version.Length == 8 &&
        !winningEdit.Version.SequenceEqual(
            competingVersion) &&
        winningEdit.Sequence ==
            duplicateFirstMessage.Sequence);

    await using (var editSqlScope =
        app.Services.CreateAsyncScope())
    {
        var editSqlDb =
            editSqlScope.ServiceProvider
                .GetRequiredService<AppDbContext>();

        var persistedEdit =
            await editSqlDb.Messages.AsNoTracking()
                .SingleAsync(item =>
                    item.MessageId == editableMessageId);

        Check("CON09 - Winning edit matches committed SQL",
            persistedEdit.Text == winningEdit.Text &&
            persistedEdit.RowVersion.SequenceEqual(
                winningEdit.Version));

        Check("CON10 - Concurrent edit creates one change event",
            await editSqlDb.ChangeFeeds.CountAsync(
                item =>
                    item.ConnectionId ==
                        attachmentConnectionId &&
                    item.MessageId ==
                        editableMessageId) == 2);
    }

    // Block alone preserves historical attachment metadata.
    var attachmentBlock =
        await attachmentRecipient.PostAsJsonAsync(
            "/api/v1/connect-me/blocks",
            new { travelerId = buddyId });

    Check("ATT29 - Attachment conversation block committed",
        attachmentBlock.StatusCode ==
            HttpStatusCode.NoContent);

    var blockedAttachmentHistory =
        await attachmentRecipient.GetAsync(
            attachmentHistoryRoute);

    var blockedAttachmentPage =
        await Read<MessageHistoryPageDto>(
            blockedAttachmentHistory);

    Check("ATT30 - Block preserves visible historical attachment",
        blockedAttachmentHistory.StatusCode ==
            HttpStatusCode.OK &&
        blockedAttachmentPage.Messages.Any(item =>
            item.MessageId == imageMessage.MessageId &&
            item.Attachments.Any(a =>
                a.AttachmentId == imageId)));

    var blockedAttachmentSend =
        await SendAttachmentAsync(
            unassignedId, "Image", Guid.NewGuid());

    Check("ATT31 - Block prevents new attachment association",
        blockedAttachmentSend.StatusCode is
            HttpStatusCode.Forbidden or
            HttpStatusCode.BadRequest);

    var hideAttachmentResponse =
        await attachmentRecipient.PostAsJsonAsync(
            $"/api/v1/connect-me/chat/messages/{imageMessage.MessageId}/delete-for-me",
            new { operationId = Guid.NewGuid() });

    Check("ATT32 - Actor-specific historical deletion succeeds",
        hideAttachmentResponse.StatusCode ==
            HttpStatusCode.OK);

    var hiddenAttachmentHistory =
        await attachmentRecipient.GetAsync(
            attachmentHistoryRoute);

    var hiddenAttachmentPage =
        await Read<MessageHistoryPageDto>(
            hiddenAttachmentHistory);

    Check("ATT33 - Hidden attachment absent from recipient history",
        hiddenAttachmentHistory.StatusCode ==
            HttpStatusCode.OK &&
        !hiddenAttachmentPage.Messages.Any(item =>
            item.MessageId == imageMessage.MessageId ||
            item.Attachments.Any(a =>
                a.AttachmentId == imageId)));

    var senderPreservedHistory =
        await attachmentSender.GetAsync(
            attachmentHistoryRoute);

    var senderPreservedPage =
        await Read<MessageHistoryPageDto>(
            senderPreservedHistory);

    Check("ATT34 - Other participant retains attachment history",
        senderPreservedHistory.StatusCode ==
            HttpStatusCode.OK &&
        senderPreservedPage.Messages.Any(item =>
            item.MessageId == imageMessage.MessageId &&
            item.Attachments.Any(a =>
                a.AttachmentId == imageId)));

    await using (var hiddenScope =
        app.Services.CreateAsyncScope())
    {
        var hiddenDb =
            hiddenScope.ServiceProvider
                .GetRequiredService<AppDbContext>();

        var hiddenRepository =
            new Solo_Mate_backend.Repositories.ConnectMe
                .ConnectMeAttachmentRepository(hiddenDb);

        Check("ATT35 - Repository denies hidden attachment to recipient",
            !await hiddenRepository.CanAccessAttachmentAsync(
                imageId, outsiderId));

        Check("ATT36 - Repository preserves sender attachment access",
            await hiddenRepository.CanAccessAttachmentAsync(
                imageId, buddyId));

        Check("ATT37 - Blocked association leaves attachment unassigned",
            await hiddenDb.Attachments.AnyAsync(
                item =>
                    item.AttachmentId == unassignedId &&
                    item.MessageId == null));

        int revokedPdf =
            await hiddenDb.Attachments
                .Where(item =>
                    item.AttachmentId == pdfId &&
                    item.ConnectionId ==
                        attachmentConnectionId &&
                    item.UploaderId == buddyId)
                .ExecuteUpdateAsync(setters =>
                    setters.SetProperty(
                        item => item.RevokedAt,
                        DateTimeOffset.UtcNow));

        Check("ATT38 - Synthetic PDF metadata revoked",
            revokedPdf == 1);

        Check("ATT39 - Revoked historical attachment denied to both",
            !await hiddenRepository.CanAccessAttachmentAsync(
                pdfId, buddyId) &&
            !await hiddenRepository.CanAccessAttachmentAsync(
                pdfId, outsiderId));
    }

    var revokedHistoryResponse =
        await attachmentRecipient.GetAsync(
            attachmentHistoryRoute);

    var revokedHistoryPage =
        await Read<MessageHistoryPageDto>(
            revokedHistoryResponse);

    Check("ATT40 - Revoked attachment absent from REST history",
        revokedHistoryResponse.StatusCode ==
            HttpStatusCode.OK &&
        !revokedHistoryPage.Messages.Any(item =>
            item.Attachments.Any(a =>
                a.AttachmentId == pdfId)));

    Console.WriteLine(
        "Attachment scope: metadata only; physical storage not used.");

    // Reuse only the synthetic attachment conversation.
    // A previous test created a directional block.
    // Remove that fixture block before new communication.

    var pmUnblock =
        await attachmentRecipient.DeleteAsync(
            $"/api/v1/connect-me/blocks/{buddyId}");

    Check("PMC01 - Synthetic conversation unblocked",
        pmUnblock.StatusCode ==
            HttpStatusCode.NoContent);

    string pmRoot =
        $"/api/v1/connect-me/chat/connections/{attachmentConnectionId}";

    async Task<byte[]?> LoadPreferenceVersionAsync()
    {
        await using var scope =
            app.Services.CreateAsyncScope();

        var db = scope.ServiceProvider
            .GetRequiredService<AppDbContext>();

        return await db.ConversationPreferences
            .AsNoTracking()
            .Where(item =>
                item.ConnectionId ==
                    attachmentConnectionId &&
                item.UserId == buddyId)
            .Select(item => item.RowVersion)
            .SingleOrDefaultAsync();
    }

    async Task<HttpResponseMessage> PatchPreferenceAsync(
        object body)
    {
        using var request =
            new HttpRequestMessage(
                HttpMethod.Patch,
                pmRoot + "/preferences")
            {
                Content = JsonContent.Create(body)
            };

        return await attachmentSender.SendAsync(
            request);
    }

    async Task<HttpResponseMessage[]> RunPmRaceAsync(
        Func<Task<HttpResponseMessage>> first,
        Func<Task<HttpResponseMessage>> second)
    {
        var gate = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        async Task<HttpResponseMessage> ExecuteAsync(
            Func<Task<HttpResponseMessage>> action)
        {
            await gate.Task;
            return await action();
        }

        var firstTask = ExecuteAsync(first);
        var secondTask = ExecuteAsync(second);

        gate.SetResult(true);

        var responses =
            await Task.WhenAll(
                firstTask, secondTask);

        Console.WriteLine(
            $"Personal mutation race: " +
            $"HTTP {(int)responses[0].StatusCode}, " +
            $"HTTP {(int)responses[1].StatusCode}");

        return responses;
    }

    async Task<MessageResponseDto> CreatePmMessageAsync()
    {
        using var response =
            await attachmentRecipient.PostAsJsonAsync(
                "/api/v1/connect-me/chat/messages",
                new
                {
                    connectionId =
                        attachmentConnectionId,
                    clientMessageId = Guid.NewGuid(),
                    kind = "Text",
                    text = "Synthetic personal mutation fixture"
                });

        if (response.StatusCode != HttpStatusCode.OK)
            throw new InvalidOperationException(
                "Synthetic message setup failed.");

        return await Read<MessageResponseDto>(
            response);
    }

    byte[]? initialPmVersion =
        await LoadPreferenceVersionAsync();

    var initializedPreference =
        await PatchPreferenceAsync(
            new
            {
                isPinned = false,
                isMuted = false,
                isArchived = false,
                markedUnread = false,
                expectedVersion =
                    initialPmVersion is null
                        ? null
                        : Convert.ToBase64String(
                            initialPmVersion)
            });

    Check("PMC02 - Preference fixture initialized",
        initializedPreference.StatusCode ==
            HttpStatusCode.OK);

    // Scenario 1: concurrent versioned preference updates.
    // Both operations make a real change.

    byte[] pmVersion =
        (await LoadPreferenceVersionAsync())!;

    string pmVersionText =
        Convert.ToBase64String(pmVersion);

    var preferenceRace =
        await RunPmRaceAsync(
            () => PatchPreferenceAsync(
                new
                {
                    isPinned = true,
                    expectedVersion = pmVersionText
                }),
            () => PatchPreferenceAsync(
                new
                {
                    isMuted = true,
                    expectedVersion = pmVersionText
                }));

    Check("PMC03 - Exactly one preference update succeeds",
        preferenceRace.Count(item =>
            item.StatusCode ==
                HttpStatusCode.OK) == 1);

    Check("PMC04 - Competing preference update conflicts",
        preferenceRace.Count(item =>
            item.StatusCode ==
                HttpStatusCode.Conflict) == 1);

    await using (var pmScope =
        app.Services.CreateAsyncScope())
    {
        var pmDb = pmScope.ServiceProvider
            .GetRequiredService<AppDbContext>();

        var committedPreference =
            await pmDb.ConversationPreferences
                .AsNoTracking()
                .SingleAsync(item =>
                    item.ConnectionId ==
                        attachmentConnectionId &&
                    item.UserId == buddyId);

        Check("PMC05 - Only winning preference change persisted",
            committedPreference.IsPinned !=
                committedPreference.IsMuted);

        Check("PMC06 - Preference rowversion advanced",
            committedPreference.RowVersion.Length == 8 &&
            !committedPreference.RowVersion.SequenceEqual(
                pmVersion));
    }

    // Scenario 2: equivalent concurrent Clear Chat requests.

    await CreatePmMessageAsync();

    Guid sameClearOperation =
        Guid.NewGuid();

    string sameClearVersion =
        Convert.ToBase64String(
            (await LoadPreferenceVersionAsync())!);

    var sameClearBody = new
    {
        operationId = sameClearOperation,
        expectedVersion = sameClearVersion
    };

    var clearRace =
        await RunPmRaceAsync(
            () => attachmentSender.PostAsJsonAsync(
                pmRoot + "/clear",
                sameClearBody),
            () => attachmentSender.PostAsJsonAsync(
                pmRoot + "/clear",
                sameClearBody));

    Check("PMC07 - Equivalent concurrent clear requests succeed",
        clearRace.All(item =>
            item.StatusCode ==
                HttpStatusCode.OK));

    var clearFirst =
        await Read<MutationResultDto>(
            clearRace[0]);

    var clearSecond =
        await Read<MutationResultDto>(
            clearRace[1]);

    Check("PMC08 - Clear replay returns identical committed result",
        clearFirst.OperationId ==
            clearSecond.OperationId &&
        clearFirst.CutoffSequence ==
            clearSecond.CutoffSequence &&
        clearFirst.CompletedAt ==
            clearSecond.CompletedAt &&
        clearFirst.PreferenceVersion!
            .SequenceEqual(
                clearSecond.PreferenceVersion!));

    await using (var clearScope =
        app.Services.CreateAsyncScope())
    {
        var clearDb =
            clearScope.ServiceProvider
                .GetRequiredService<AppDbContext>();

        Check("PMC09 - Equivalent clear persists one operation",
            await clearDb.MutationOperations.CountAsync(
                item =>
                    item.UserId == buddyId &&
                    item.OperationId ==
                        sameClearOperation) == 1);
    }

    // Scenario 3: different personal mutations with same version.

    await CreatePmMessageAsync();

    Guid competingClearId =
        Guid.NewGuid();

    Guid competingDeleteId =
        Guid.NewGuid();

    string competingPmVersion =
        Convert.ToBase64String(
            (await LoadPreferenceVersionAsync())!);

    var mixedRace =
        await RunPmRaceAsync(
            () => attachmentSender.PostAsJsonAsync(
                pmRoot + "/clear",
                new
                {
                    operationId = competingClearId,
                    expectedVersion =
                        competingPmVersion
                }),
            () => attachmentSender.PostAsJsonAsync(
                pmRoot + "/delete",
                new
                {
                    operationId = competingDeleteId,
                    expectedVersion =
                        competingPmVersion
                }));

    Check("PMC10 - One clear/delete operation succeeds",
        mixedRace.Count(item =>
            item.StatusCode ==
                HttpStatusCode.OK) == 1);

    Check("PMC11 - Competing clear/delete returns conflict",
        mixedRace.Count(item =>
            item.StatusCode ==
                HttpStatusCode.Conflict) == 1);

    await using (var mixedScope =
        app.Services.CreateAsyncScope())
    {
        var mixedDb =
            mixedScope.ServiceProvider
                .GetRequiredService<AppDbContext>();

        Check("PMC12 - Only winning mixed mutation persisted",
            await mixedDb.MutationOperations.CountAsync(
                item =>
                    item.UserId == buddyId &&
                    (item.OperationId ==
                        competingClearId ||
                     item.OperationId ==
                        competingDeleteId)) == 1);
    }

    // Scenario 4: duplicate Delete for Me operation.

    var personalMessage =
        await CreatePmMessageAsync();

    Guid hideOperationId =
        Guid.NewGuid();

    string personalDeleteRoute =
        $"/api/v1/connect-me/chat/messages/" +
        $"{personalMessage.MessageId}/delete-for-me";

    var hideRace =
        await RunPmRaceAsync(
            () => attachmentSender.PostAsJsonAsync(
                personalDeleteRoute,
                new { operationId = hideOperationId }),
            () => attachmentSender.PostAsJsonAsync(
                personalDeleteRoute,
                new { operationId = hideOperationId }));

    Check("PMC13 - Equivalent concurrent personal deletion succeeds",
        hideRace.All(item =>
            item.StatusCode ==
                HttpStatusCode.OK));

    var hideFirst =
        await Read<MutationResultDto>(
            hideRace[0]);

    var hideSecond =
        await Read<MutationResultDto>(
            hideRace[1]);

    Check("PMC14 - Personal deletion replay remains identical",
        hideFirst.OperationId ==
            hideSecond.OperationId &&
        hideFirst.MessageId ==
            personalMessage.MessageId &&
        hideSecond.MessageId ==
            personalMessage.MessageId &&
        hideFirst.CompletedAt ==
            hideSecond.CompletedAt);

    await using (var hideScope =
        app.Services.CreateAsyncScope())
    {
        var hideDb =
            hideScope.ServiceProvider
                .GetRequiredService<AppDbContext>();

        Check("PMC15 - Exactly one actor-specific visibility row",
            await hideDb.MessageVisibilities.CountAsync(
                item =>
                    item.MessageId ==
                        personalMessage.MessageId &&
                    item.UserId == buddyId) == 1);

        Check("PMC16 - Other participant message remains intact",
            await hideDb.Messages.AnyAsync(
                item =>
                    item.MessageId ==
                        personalMessage.MessageId &&
                    item.DeletedForEveryoneAt == null) &&
            !await hideDb.MessageVisibilities.AnyAsync(
                item =>
                    item.MessageId ==
                        personalMessage.MessageId &&
                    item.UserId == outsiderId));
    }

    // Scenario 5: Clear Chat vs incoming message.
    // Either legal serialization order is accepted.

    Guid simultaneousMessageId =
        Guid.NewGuid();

    Guid simultaneousClearId =
        Guid.NewGuid();

    string simultaneousVersion =
        Convert.ToBase64String(
            (await LoadPreferenceVersionAsync())!);

    var sendClearRace =
        await RunPmRaceAsync(
            () => attachmentSender.PostAsJsonAsync(
                pmRoot + "/clear",
                new
                {
                    operationId =
                        simultaneousClearId,
                    expectedVersion =
                        simultaneousVersion
                }),
            () => attachmentRecipient.PostAsJsonAsync(
                "/api/v1/connect-me/chat/messages",
                new
                {
                    connectionId =
                        attachmentConnectionId,
                    clientMessageId =
                        simultaneousMessageId,
                    kind = "Text",
                    text = "Synthetic concurrent incoming message"
                }));

    Check("PMC17 - Clear and incoming message complete successfully",
        sendClearRace.All(item =>
            item.StatusCode ==
                HttpStatusCode.OK));

    var concurrentClear =
        await Read<MutationResultDto>(
            sendClearRace[0]);

    var concurrentMessage =
        await Read<MessageResponseDto>(
            sendClearRace[1]);

    Check("PMC18 - Committed clear cutoff is valid",
        concurrentClear.CutoffSequence.HasValue &&
        concurrentClear.CutoffSequence.Value >= 0 &&
        concurrentClear.CutoffSequence.Value <=
            concurrentMessage.Sequence);

    var pmHistory =
        await attachmentSender.GetAsync(
            attachmentHistoryRoute);

    var pmHistoryPage =
        await Read<MessageHistoryPageDto>(
            pmHistory);

    bool expectedVisible =
        concurrentMessage.Sequence >
            concurrentClear.CutoffSequence!.Value;

    bool actualVisible =
        pmHistoryPage.Messages.Any(
            item =>
                item.MessageId ==
                    concurrentMessage.MessageId);

    Check("PMC19 - History visibility matches committed cutoff",
        pmHistory.StatusCode ==
            HttpStatusCode.OK &&
        actualVisible == expectedVisible);

    await using (var cutoffScope =
        app.Services.CreateAsyncScope())
    {
        var cutoffDb =
            cutoffScope.ServiceProvider
                .GetRequiredService<AppDbContext>();

        Check("PMC20 - Database cutoff matches committed response",
            await cutoffDb.ConversationPreferences.AnyAsync(
                item =>
                    item.ConnectionId ==
                        attachmentConnectionId &&
                    item.UserId == buddyId &&
                    item.LastClearedSequence ==
                        concurrentClear.CutoffSequence));

        Check("PMC21 - Concurrent incoming message persisted once",
            await cutoffDb.Messages.CountAsync(
                item =>
                    item.ConnectionId ==
                        attachmentConnectionId &&
                    item.ClientMessageId ==
                        simultaneousMessageId) == 1);
    }

    // Scenario 6: repeated preference vs message races.
    // No automatic retry or relaxed assertion is allowed.

    int pmCompletedRounds = 0;

    bool pmResponsesValid = true;
    bool pmMessagesValid = true;
    bool pmPreferencesValid = true;

    for (int round = 0; round < 5; round++)
    {
        var currentVersion =
            Convert.ToBase64String(
                (await LoadPreferenceVersionAsync())!);

        Guid currentClientId =
            Guid.NewGuid();

        bool expectedArchive =
            round % 2 == 0;

        var repeatedRace =
            await RunPmRaceAsync(
                () => PatchPreferenceAsync(
                    new
                    {
                        isArchived =
                            expectedArchive,
                        expectedVersion =
                            currentVersion
                    }),
                () => attachmentRecipient.PostAsJsonAsync(
                    "/api/v1/connect-me/chat/messages",
                    new
                    {
                        connectionId =
                            attachmentConnectionId,
                        clientMessageId =
                            currentClientId,
                        kind = "Text",
                        text =
                            "Synthetic repeated mutation race"
                    }));

        pmResponsesValid &=
            repeatedRace.All(item =>
                item.StatusCode ==
                    HttpStatusCode.OK);

        await using var repeatedScope =
            app.Services.CreateAsyncScope();

        var repeatedDb =
            repeatedScope.ServiceProvider
                .GetRequiredService<AppDbContext>();

        pmMessagesValid &=
            await repeatedDb.Messages.CountAsync(
                item =>
                    item.ConnectionId ==
                        attachmentConnectionId &&
                    item.ClientMessageId ==
                        currentClientId) == 1;

        pmPreferencesValid &=
            await repeatedDb.ConversationPreferences
                .AnyAsync(item =>
                    item.ConnectionId ==
                        attachmentConnectionId &&
                    item.UserId == buddyId &&
                    item.IsArchived ==
                        expectedArchive);

        pmCompletedRounds++;
    }

    Check("PMC22 - Five repeated preference/send races executed",
        pmCompletedRounds == 5);

    Check("PMC23 - All repeated concurrent responses successful",
        pmResponsesValid);

    Check("PMC24 - Every concurrent message persisted once",
        pmMessagesValid);

    Check("PMC25 - All final preference states correct",
        pmPreferencesValid);

    // Search tests reuse synthetic fixtures only.
    // No existing regression assertion is removed.

    async Task<MessageHistoryPageDto> SearchPageAsync(
        HttpClient searchClient,
        string route,
        string query)
    {
        using var response =
            await searchClient.GetAsync(route + query);

        if (response.StatusCode != HttpStatusCode.OK)
        {
            throw new InvalidOperationException(
                $"Search request failed: HTTP {(int)response.StatusCode}");
        }

        return await Read<MessageHistoryPageDto>(response);
    }

    string SearchQuery(string text)
    {
        return "?search=" + Uri.EscapeDataString(text);
    }

    async Task<MessageResponseDto> SearchFixtureAsync(
        string text)
    {
        using var response =
            await attachmentRecipient.PostAsJsonAsync(
                "/api/v1/connect-me/chat/messages",
                new
                {
                    connectionId = attachmentConnectionId,
                    clientMessageId = Guid.NewGuid(),
                    kind = "Text",
                    text
                });

        if (response.StatusCode != HttpStatusCode.OK)
            throw new InvalidOperationException(
                "Search fixture creation failed.");

        return await Read<MessageResponseDto>(response);
    }

    string searchMarker =
        "SearchAudit" + Guid.NewGuid().ToString("N");

    var searchA = await SearchFixtureAsync(
        searchMarker + " Ella");

    var searchB = await SearchFixtureAsync(
        searchMarker + " ELLA");

    var searchC = await SearchFixtureAsync(
        searchMarker + " Kandy");

    var searchWildcard = await SearchFixtureAsync(
        searchMarker + " 50%_ [Tea] ~ '");

    var searchDecoy = await SearchFixtureAsync(
        searchMarker + " 50XA Tea");

    var searchOld = await SearchFixtureAsync(
        searchMarker + " OldText");

    var searchHidden = await SearchFixtureAsync(
        searchMarker + " HiddenSecret");

    var searchPlain = await SearchPageAsync(
        attachmentSender,
        attachmentHistoryRoute,
        "?limit=50");

    Check("SCH01 - Existing unfiltered history remains usable",
        searchPlain.Messages.Any(item =>
            item.MessageId == searchA.MessageId));

    var searchCase = await SearchPageAsync(
        attachmentSender,
        attachmentHistoryRoute,
        SearchQuery(searchMarker + " ella"));

    Check("SCH02 - Case insensitive matching returns both messages",
        searchCase.Messages.Count == 2 &&
        searchCase.Messages.Select(item => item.MessageId)
            .ToHashSet().SetEquals(
                new[] { searchA.MessageId, searchB.MessageId }));

    var searchTrimmed = await SearchPageAsync(
        attachmentSender,
        attachmentHistoryRoute,
        SearchQuery("  " + searchMarker + " ella  "));

    Check("SCH03 - Surrounding whitespace trimmed",
        searchTrimmed.Messages.Select(item => item.MessageId)
            .SequenceEqual(searchCase.Messages.Select(
                item => item.MessageId)));

    var searchEmpty = await SearchPageAsync(
        attachmentSender,
        attachmentHistoryRoute,
        "?limit=50&search=");

    Check("SCH04 - Empty search preserves normal history",
        searchEmpty.Messages.Select(item => item.MessageId)
            .SequenceEqual(searchPlain.Messages.Select(
                item => item.MessageId)));

    var searchWhitespace = await SearchPageAsync(
        attachmentSender,
        attachmentHistoryRoute,
        "?limit=50&search=%20%20%20");

    Check("SCH05 - Whitespace only search has no filter",
        searchWhitespace.Messages.Select(item => item.MessageId)
            .SequenceEqual(searchPlain.Messages.Select(
                item => item.MessageId)));

    var searchBoundary = await SearchPageAsync(
        attachmentSender,
        attachmentHistoryRoute,
        SearchQuery(new string('x',100)));

    Check("SCH06 - Maximum length search accepted",
        searchBoundary.Messages.Count == 0);

    using var searchOversized =
        await attachmentSender.GetAsync(
            attachmentHistoryRoute +
            SearchQuery(new string('x',101)));

    Check("SCH07 - Oversized search rejected",
        searchOversized.StatusCode ==
            HttpStatusCode.BadRequest);

    using var searchOversizedSpaces =
        await attachmentSender.GetAsync(
            attachmentHistoryRoute +
            SearchQuery(new string(' ',101)));

    Check("SCH08 - Oversized whitespace rejected before trimming",
        searchOversizedSpaces.StatusCode ==
            HttpStatusCode.BadRequest);

    var searchLiteral = await SearchPageAsync(
        attachmentSender,
        attachmentHistoryRoute,
        SearchQuery("50%_"));

    Check("SCH09 - Percent and underscore remain literal",
        searchLiteral.Messages.Count == 1 &&
        searchLiteral.Messages[0].MessageId ==
            searchWildcard.MessageId);

    var searchBracket = await SearchPageAsync(
        attachmentSender,
        attachmentHistoryRoute,
        SearchQuery("[Tea]"));

    Check("SCH10 - SQL bracket characters remain literal",
        searchBracket.Messages.Count == 1 &&
        searchBracket.Messages[0].MessageId ==
            searchWildcard.MessageId);

    var searchEscape = await SearchPageAsync(
        attachmentSender,
        attachmentHistoryRoute,
        SearchQuery("~ '"));

    Check("SCH11 - Escape and quote characters remain literal",
        searchEscape.Messages.Count == 1 &&
        searchEscape.Messages[0].MessageId ==
            searchWildcard.MessageId);

    var searchNoMatch = await SearchPageAsync(
        attachmentSender,
        attachmentHistoryRoute,
        SearchQuery(Guid.NewGuid().ToString("N")));

    Check("SCH12 - Unknown search returns empty page",
        searchNoMatch.Messages.Count == 0 &&
        !searchNoMatch.HasMore &&
        searchNoMatch.NextCursor == null);

    var searchTextKind = await SearchPageAsync(
        attachmentSender,
        attachmentHistoryRoute,
        "?kind=Text&limit=50");

    Check("SCH13 - Text kind filter works",
        searchTextKind.Messages.Count > 0 &&
        searchTextKind.Messages.All(item =>
            item.Kind == "Text"));

    using var searchInvalidKind =
        await attachmentSender.GetAsync(
            attachmentHistoryRoute + "?kind=Unsupported");

    Check("SCH14 - Unsupported kind rejected",
        searchInvalidKind.StatusCode ==
            HttpStatusCode.BadRequest);

    var searchCombined = await SearchPageAsync(
        attachmentSender,
        attachmentHistoryRoute,
        SearchQuery(searchMarker + " Ella") +
        "&kind=Text");

    Check("SCH15 - Combined text search and kind match",
        searchCombined.Messages.Count == 2 &&
        searchCombined.Messages.All(item =>
            item.Kind == "Text"));

    var searchCombinedMismatch = await SearchPageAsync(
        attachmentSender,
        attachmentHistoryRoute,
        SearchQuery(searchMarker + " Ella") +
        "&kind=Image");

    Check("SCH16 - Combined filters apply AND semantics",
        searchCombinedMismatch.Messages.Count == 0);

    using var searchEdit =
        await attachmentRecipient.PutAsJsonAsync(
            $"/api/v1/connect-me/chat/messages/{searchOld.MessageId}",
            new
            {
                content = searchMarker + " NewText",
                expectedVersion = searchOld.Version
            });

    Check("SCH17 - Search fixture edit succeeds",
        searchEdit.StatusCode == HttpStatusCode.OK);

    var searchPreviousText = await SearchPageAsync(
        attachmentSender,
        attachmentHistoryRoute,
        SearchQuery(searchMarker + " OldText"));

    Check("SCH18 - Previous edited text cannot be searched",
        searchPreviousText.Messages.Count == 0);

    var searchCurrentText = await SearchPageAsync(
        attachmentSender,
        attachmentHistoryRoute,
        SearchQuery(searchMarker + " NewText"));

    Check("SCH19 - Current edited text searchable",
        searchCurrentText.Messages.Count == 1 &&
        searchCurrentText.Messages[0].MessageId ==
            searchOld.MessageId);

    using var searchHide =
        await attachmentSender.PostAsJsonAsync(
            $"/api/v1/connect-me/chat/messages/{searchHidden.MessageId}/delete-for-me",
            new { operationId = Guid.NewGuid() });

    Check("SCH20 - Synthetic personal hide succeeds",
        searchHide.StatusCode == HttpStatusCode.OK);

    var searchHiddenActor = await SearchPageAsync(
        attachmentSender,
        attachmentHistoryRoute,
        SearchQuery(searchMarker + " HiddenSecret"));

    Check("SCH21 - Personally deleted text excluded",
        searchHiddenActor.Messages.Count == 0);

    var searchHiddenPeer = await SearchPageAsync(
        attachmentRecipient,
        attachmentHistoryRoute,
        SearchQuery(searchMarker + " HiddenSecret"));

    Check("SCH22 - Other participant retains authorized text",
        searchHiddenPeer.Messages.Count == 1 &&
        searchHiddenPeer.Messages[0].MessageId ==
            searchHidden.MessageId);

    var searchFirstPage = await SearchPageAsync(
        attachmentRecipient,
        attachmentHistoryRoute,
        SearchQuery(searchMarker) + "&kind=Text&limit=2");

    Check("SCH23 - Filtered pagination cursor issued",
        searchFirstPage.Messages.Count == 2 &&
        searchFirstPage.HasMore &&
        !string.IsNullOrWhiteSpace(searchFirstPage.NextCursor));

    string searchCursor = Uri.EscapeDataString(
        searchFirstPage.NextCursor!);

    var searchNextPage = await SearchPageAsync(
        attachmentRecipient,
        attachmentHistoryRoute,
        SearchQuery(searchMarker) +
        "&kind=Text&limit=2&cursor=" + searchCursor);

    Check("SCH24 - Next page is descending and nonoverlapping",
        searchNextPage.Messages.Count == 2 &&
        searchNextPage.Messages.All(item =>
            item.Sequence < searchFirstPage.Messages.Last().Sequence) &&
        !searchNextPage.Messages.Select(item => item.MessageId)
            .Intersect(searchFirstPage.Messages.Select(
                item => item.MessageId)).Any());

    using var searchChangedCursor =
        await attachmentRecipient.GetAsync(
            attachmentHistoryRoute +
            SearchQuery("Different keyword") +
            "&kind=Text&limit=2&cursor=" + searchCursor);

    Check("SCH25 - Changed keyword cursor rejected",
        searchChangedCursor.StatusCode ==
            HttpStatusCode.BadRequest);

    using var searchChangedKind =
        await attachmentRecipient.GetAsync(
            attachmentHistoryRoute +
            SearchQuery(searchMarker) +
            "&kind=Image&limit=2&cursor=" + searchCursor);

    Check("SCH26 - Changed kind cursor rejected",
        searchChangedKind.StatusCode ==
            HttpStatusCode.BadRequest);

    using var searchOtherActor =
        await attachmentSender.GetAsync(
            attachmentHistoryRoute +
            SearchQuery(searchMarker) +
            "&kind=Text&limit=2&cursor=" + searchCursor);

    Check("SCH27 - Cursor cannot be reused by another participant",
        searchOtherActor.StatusCode ==
            HttpStatusCode.BadRequest ||
        searchOtherActor.StatusCode ==
            HttpStatusCode.Forbidden);

    // Buddy is also a participant in the original conversation.
    // The search marker must never cross the conversation boundary.

    var searchOtherConversation = await SearchPageAsync(
        attachmentSender,
        historyRoute,
        SearchQuery(searchMarker));

    Check("SCH28 - Search is isolated to requested conversation",
        searchOtherConversation.Messages.Count == 0);

    using var searchOutsider =
        await attachmentRecipient.GetAsync(
            historyRoute + SearchQuery("Synthetic"));

    Check("SCH29 - Active nonparticipant search denied",
        searchOutsider.StatusCode ==
            HttpStatusCode.Forbidden);

    var searchDisconnected = await SearchPageAsync(
        attachmentSender,
        historyRoute,
        SearchQuery("Synthetic Connect Me"));

    Check("SCH30 - Disconnected historical search preserved",
        searchDisconnected.Messages.Any(item =>
            item.MessageId == message.MessageId));

    // The earlier attachment regression revoked the PDF
    // and hid the image specifically for outsiderId.

    var searchRevokedPdf = await SearchPageAsync(
        attachmentRecipient,
        attachmentHistoryRoute,
        "?kind=Pdf");

    Check("SCH31 - Revoked PDF excluded from shared media",
        searchRevokedPdf.Messages.Count == 0);

    var searchHiddenImage = await SearchPageAsync(
        attachmentRecipient,
        attachmentHistoryRoute,
        "?kind=Image");

    Check("SCH32 - Personally hidden image excluded",
        searchHiddenImage.Messages.Count == 0);

    // Create fresh Ready metadata for positive media tests.
    // Physical files and public URLs remain excluded.

    Guid searchImageId = Guid.NewGuid();
    Guid searchPdfId = Guid.NewGuid();

    await using (var searchMediaScope =
        app.Services.CreateAsyncScope())
    {
        var db = searchMediaScope.ServiceProvider
            .GetRequiredService<AppDbContext>();

        db.Attachments.AddRange(
            NewFixtureAttachment(
                searchImageId, buddyId,
                attachmentConnectionId,
                "image/png", "Ready"),
            NewFixtureAttachment(
                searchPdfId, buddyId,
                attachmentConnectionId,
                "application/pdf", "Ready"));

        await db.SaveChangesAsync();
    }

    using var searchImageSend =
        await SendAttachmentAsync(
            searchImageId, "Image", Guid.NewGuid());

    using var searchPdfSend =
        await SendAttachmentAsync(
            searchPdfId, "Pdf", Guid.NewGuid());

    Check("SCH33 - New eligible media fixtures persisted",
        searchImageSend.StatusCode == HttpStatusCode.OK &&
        searchPdfSend.StatusCode == HttpStatusCode.OK);

    var searchImages = await SearchPageAsync(
        attachmentRecipient,
        attachmentHistoryRoute,
        "?kind=Image");

    Check("SCH34 - Authorized image filter returns eligible metadata",
        searchImages.Messages.Count == 1 &&
        searchImages.Messages[0].Kind == "Image" &&
        searchImages.Messages[0].Attachments.Any(a =>
            a.AttachmentId == searchImageId));

    var searchPdfs = await SearchPageAsync(
        attachmentRecipient,
        attachmentHistoryRoute,
        "?kind=Pdf");

    Check("SCH35 - Authorized PDF filter returns eligible metadata",
        searchPdfs.Messages.Count == 1 &&
        searchPdfs.Messages[0].Kind == "Pdf" &&
        searchPdfs.Messages[0].Attachments.Any(a =>
            a.AttachmentId == searchPdfId));

    using var searchPrivacy =
        await attachmentRecipient.GetAsync(
            attachmentHistoryRoute + "?kind=Image");

    Check("SCH36 - Search media exposes no private storage identifier",
        searchPrivacy.StatusCode == HttpStatusCode.OK &&
        PayloadContainsNoStorageMetadata(
            await searchPrivacy.Content.ReadAsStringAsync()));

    using var searchBlock =
        await attachmentRecipient.PostAsJsonAsync(
            "/api/v1/connect-me/blocks",
            new { travelerId = buddyId });

    Check("SCH37 - Synthetic block succeeds",
        searchBlock.StatusCode == HttpStatusCode.NoContent);

    var searchBlockedHistory = await SearchPageAsync(
        attachmentRecipient,
        attachmentHistoryRoute,
        SearchQuery(searchMarker + " Ella"));

    Check("SCH38 - Block preserves authorized text search",
        searchBlockedHistory.Messages.Count == 2);

    var searchBlockedMedia = await SearchPageAsync(
        attachmentRecipient,
        attachmentHistoryRoute,
        "?kind=Image");

    Check("SCH39 - Block preserves authorized shared metadata",
        searchBlockedMedia.Messages.Count == 1 &&
        searchBlockedMedia.Messages[0].Attachments.Any(
            a => a.AttachmentId == searchImageId));

    using var searchDeniedSend =
        await attachmentRecipient.PostAsJsonAsync(
            "/api/v1/connect-me/chat/messages",
            new
            {
                connectionId = attachmentConnectionId,
                clientMessageId = Guid.NewGuid(),
                kind = "Text",
                text = "Must remain blocked"
            });

    Check("SCH40 - Reading search does not restore communication",
        searchDeniedSend.StatusCode is
            HttpStatusCode.Forbidden or
            HttpStatusCode.BadRequest);

    using var searchUnblock =
        await attachmentRecipient.DeleteAsync(
            $"/api/v1/connect-me/blocks/{buddyId}");

    Check("SCH41 - Synthetic block removed",
        searchUnblock.StatusCode == HttpStatusCode.NoContent);

    string searchClearVersion = Convert.ToBase64String(
        (await LoadPreferenceVersionAsync())!);

    using var searchClear =
        await attachmentSender.PostAsJsonAsync(
            pmRoot + "/clear",
            new
            {
                operationId = Guid.NewGuid(),
                expectedVersion = searchClearVersion
            });

    Check("SCH42 - Search Clear Chat fixture succeeds",
        searchClear.StatusCode == HttpStatusCode.OK);

    var searchCleared = await SearchPageAsync(
        attachmentSender,
        attachmentHistoryRoute,
        SearchQuery(searchMarker));

    Check("SCH43 - Clear Chat excludes earlier matching messages",
        searchCleared.Messages.Count == 0);

    var searchClearedMedia = await SearchPageAsync(
        attachmentSender,
        attachmentHistoryRoute,
        "?kind=Image");

    Check("SCH44 - Clear Chat excludes earlier media",
        searchClearedMedia.Messages.Count == 0);

    var searchPeerAfterClear = await SearchPageAsync(
        attachmentRecipient,
        attachmentHistoryRoute,
        SearchQuery(searchMarker + " Ella"));

    Check("SCH45 - Personal clear does not affect other participant",
        searchPeerAfterClear.Messages.Count == 2);

    // All new tests use existing synthetic users and
    // synthetic conversations. No real account is changed.

    string finalSearchMarker =
        "FinalSearch" + Guid.NewGuid().ToString("N");

    using var finalLocationSend =
        await attachmentRecipient.PostAsJsonAsync(
            "/api/v1/connect-me/chat/messages",
            new
            {
                connectionId = attachmentConnectionId,
                clientMessageId = Guid.NewGuid(),
                kind = "Location",
                text = finalSearchMarker,
                location = new
                {
                    latitude = 6.5,
                    longitude = 80.5,
                    label = "Synthetic shared location"
                }
            });

    Check("FSC01 - Location message fixture accepted",
        finalLocationSend.StatusCode ==
            HttpStatusCode.OK);

    var finalLocation =
        await Read<MessageResponseDto>(
            finalLocationSend);

    var finalLocationPage =
        await SearchPageAsync(
            attachmentSender,
            attachmentHistoryRoute,
            "?kind=Location");

    Check("FSC02 - Location filter returns explicitly shared location",
        finalLocationPage.Messages.Count == 1 &&
        finalLocationPage.Messages[0].MessageId ==
            finalLocation.MessageId &&
        finalLocationPage.Messages[0].Kind == "Location" &&
        finalLocationPage.Messages[0].Location?.Latitude ==
            6.5 &&
        finalLocationPage.Messages[0].Location?.Longitude ==
            80.5);

    using var finalContactSend =
        await attachmentRecipient.PostAsJsonAsync(
            "/api/v1/connect-me/chat/messages",
            new
            {
                connectionId = attachmentConnectionId,
                clientMessageId = Guid.NewGuid(),
                kind = "Contact",
                text = finalSearchMarker,
                contact = new
                {
                    displayName = "Synthetic Shared Contact",
                    phoneNumber = "+10000000000"
                }
            });

    Check("FSC03 - Contact message fixture accepted",
        finalContactSend.StatusCode ==
            HttpStatusCode.OK);

    var finalContact =
        await Read<MessageResponseDto>(
            finalContactSend);

    var finalContactPage =
        await SearchPageAsync(
            attachmentSender,
            attachmentHistoryRoute,
            "?kind=Contact");

    Check("FSC04 - Contact filter returns explicitly shared contact",
        finalContactPage.Messages.Count == 1 &&
        finalContactPage.Messages[0].MessageId ==
            finalContact.MessageId &&
        finalContactPage.Messages[0].Kind == "Contact" &&
        finalContactPage.Messages[0].Contact?.DisplayName ==
            "Synthetic Shared Contact" &&
        finalContactPage.Messages[0].Contact?.PhoneNumber ==
            "+10000000000");

    var finalCombinedLocation =
        await SearchPageAsync(
            attachmentSender,
            attachmentHistoryRoute,
            SearchQuery(finalSearchMarker) +
                "&kind=Location");

    Check("FSC05 - Combined Location filter uses AND semantics",
        finalCombinedLocation.Messages.Count == 1 &&
        finalCombinedLocation.Messages[0].MessageId ==
            finalLocation.MessageId);

    var finalCombinedContact =
        await SearchPageAsync(
            attachmentSender,
            attachmentHistoryRoute,
            SearchQuery(finalSearchMarker) +
                "&kind=Contact");

    Check("FSC06 - Combined Contact filter uses AND semantics",
        finalCombinedContact.Messages.Count == 1 &&
        finalCombinedContact.Messages[0].MessageId ==
            finalContact.MessageId);

    var finalContactHiddenMetadata =
        await SearchPageAsync(
            attachmentSender,
            attachmentHistoryRoute,
            SearchQuery("Synthetic Shared Contact"));

    Check("FSC07 - Keyword search does not search contact payload",
        finalContactHiddenMetadata.Messages.Count == 0);

    var finalLocationHiddenMetadata =
        await SearchPageAsync(
            attachmentSender,
            attachmentHistoryRoute,
            SearchQuery("Synthetic shared location"));

    Check("FSC08 - Keyword search does not search location payload",
        finalLocationHiddenMetadata.Messages.Count == 0);

    // Test component-level validation against the actual
    // repository, without going through HTTP model binding.

    await using (var finalComponentScope =
        app.Services.CreateAsyncScope())
    {
        var queryRepository =
            finalComponentScope.ServiceProvider
                .GetRequiredService<
                    Solo_Mate_backend.Interfaces.Repositories
                        .ConnectMe.IConnectMeQueryRepository>();

        var componentBaseline =
            await queryRepository.GetMessageHistoryAsync(
                buddyId,
                attachmentConnectionId,
                new MessageHistoryRequestDto
                {
                    Limit = 50
                });

        var componentBlank =
            await queryRepository.GetMessageHistoryAsync(
                buddyId,
                attachmentConnectionId,
                new MessageHistoryRequestDto
                {
                    Search = "   ",
                    Limit = 50
                });

        Check("FSC09 - Repository normalizes blank search",
            componentBaseline.Messages
                .Select(item => item.MessageId)
                .SequenceEqual(
                    componentBlank.Messages
                        .Select(item => item.MessageId)));

        async Task<bool> RejectComponentAsync(
            MessageHistoryRequestDto request)
        {
            try
            {
                await queryRepository.GetMessageHistoryAsync(
                    buddyId,
                    attachmentConnectionId,
                    request);

                return false;
            }
            catch (System.ComponentModel.DataAnnotations
                .ValidationException)
            {
                return true;
            }
        }

        Check("FSC10 - Repository rejects oversized search",
            await RejectComponentAsync(
                new MessageHistoryRequestDto
                {
                    Search = new string(' ',101)
                }));

        Check("FSC11 - Repository rejects unsupported kind",
            await RejectComponentAsync(
                new MessageHistoryRequestDto
                {
                    Kind = "Unsupported"
                }));

        Check("FSC12 - Repository rejects filtered AfterSequence",
            await RejectComponentAsync(
                new MessageHistoryRequestDto
                {
                    Search = finalSearchMarker,
                    AfterSequence = 0
                }));
    }

    // The cursor belongs to outsiderId in the
    // buddy/outsider attachment conversation.
    // Test a different conversation where outsiderId
    // is also an authorized participant.

    string finalRaceHistoryRoute =
        $"/api/v1/connect-me/chat/connections/{raceConnectionId}/messages";

    using var finalCrossConversationCursor =
        await attachmentRecipient.GetAsync(
            finalRaceHistoryRoute +
            SearchQuery(searchMarker) +
            "&kind=Text&limit=2&cursor=" +
            searchCursor);

    Check("FSC13 - Cursor cannot cross authorized conversations",
        finalCrossConversationCursor.StatusCode ==
            HttpStatusCode.BadRequest ||
        finalCrossConversationCursor.StatusCode ==
            HttpStatusCode.Forbidden);

    string rawFinalCursor =
        searchFirstPage.NextCursor!;

    // Change a character inside the signed cursor rather
    // than altering only potentially unused Base64 bits.

    int tamperPosition = rawFinalCursor.Length / 2;

    char replacement =
        rawFinalCursor[tamperPosition] == 'A'
            ? 'B' : 'A';

    string tamperedFinalCursor =
        rawFinalCursor[..tamperPosition] +
        replacement +
        rawFinalCursor[(tamperPosition + 1)..];

    using var finalTamperResponse =
        await attachmentRecipient.GetAsync(
            attachmentHistoryRoute +
            SearchQuery(searchMarker) +
            "&kind=Text&limit=2&cursor=" +
            Uri.EscapeDataString(tamperedFinalCursor));

    Check("FSC14 - Tampered signed cursor rejected",
        finalTamperResponse.StatusCode ==
            HttpStatusCode.BadRequest);

    var completeFinalSearch =
        await SearchPageAsync(
            attachmentRecipient,
            attachmentHistoryRoute,
            SearchQuery(searchMarker) +
                "&kind=Text&limit=50");

    var pagedFinalIds = new List<Guid>();

    string? finalNextCursor = null;
    int finalPageCount = 0;
    long previousFinalSequence = long.MaxValue;
    bool finalOrderValid = true;

    do
    {
        string currentQuery =
            SearchQuery(searchMarker) +
            "&kind=Text&limit=2";

        if (finalNextCursor is not null)
            currentQuery += "&cursor=" +
                Uri.EscapeDataString(finalNextCursor);

        var currentPage =
            await SearchPageAsync(
                attachmentRecipient,
                attachmentHistoryRoute,
                currentQuery);

        foreach (var item in currentPage.Messages)
        {
            finalOrderValid &=
                item.Sequence < previousFinalSequence;

            previousFinalSequence = item.Sequence;

            pagedFinalIds.Add(item.MessageId);
        }

        finalNextCursor = currentPage.NextCursor;

        finalPageCount++;

        if (finalPageCount > 20)
            throw new InvalidOperationException(
                "Search pagination did not terminate.");

    } while (finalNextCursor is not null);

    Check("FSC15 - Full search pagination is deterministic",
        finalOrderValid &&
        finalPageCount > 1);

    Check("FSC16 - Search pagination has no omissions or duplicates",
        pagedFinalIds.Count ==
            pagedFinalIds.Distinct().Count() &&
        pagedFinalIds.SequenceEqual(
            completeFinalSearch.Messages
                .Select(item => item.MessageId)));

    // Snapshot all relevant persisted state for the
    // synthetic conversation before read-only operations.

    async Task<string> FinalReadOnlySnapshotAsync()
    {
        await using var snapshotScope =
            app.Services.CreateAsyncScope();

        var db = snapshotScope.ServiceProvider
            .GetRequiredService<AppDbContext>();

        var conversation =
            await db.Connections.AsNoTracking()
                .SingleAsync(item =>
                    item.ConnectionId ==
                        attachmentConnectionId);

        var messages =
            await db.Messages.AsNoTracking()
                .Where(item =>
                    item.ConnectionId ==
                        attachmentConnectionId)
                .OrderBy(item => item.MessageId)
                .ToListAsync();

        var ids = messages
            .Select(item => item.MessageId)
            .ToArray();

        var preferences =
            await db.ConversationPreferences.AsNoTracking()
                .Where(item =>
                    item.ConnectionId ==
                        attachmentConnectionId)
                .OrderBy(item => item.UserId)
                .ToListAsync();

        var receipts =
            await db.MessageReceipts.AsNoTracking()
                .Where(item => ids.Contains(item.MessageId))
                .OrderBy(item => item.MessageId)
                .ThenBy(item => item.RecipientId)
                .ToListAsync();

        var visibility =
            await db.MessageVisibilities.AsNoTracking()
                .Where(item => ids.Contains(item.MessageId))
                .OrderBy(item => item.MessageId)
                .ThenBy(item => item.UserId)
                .ToListAsync();

        var media =
            await db.Attachments.AsNoTracking()
                .Where(item =>
                    item.ConnectionId ==
                        attachmentConnectionId)
                .OrderBy(item => item.AttachmentId)
                .ToListAsync();

        var changes =
            await db.ChangeFeeds.CountAsync(item =>
                item.ConnectionId ==
                    attachmentConnectionId);

        var mutations =
            await db.MutationOperations.CountAsync(item =>
                item.ConnectionId ==
                    attachmentConnectionId);

        var blocks =
            await db.Blocks.CountAsync(item =>
                (item.BlockerId == buddyId &&
                 item.BlockedId == outsiderId) ||
                (item.BlockerId == outsiderId &&
                 item.BlockedId == buddyId));

        // The snapshot remains in memory. No private
        // attachment storage keys are written to evidence.
        return JsonSerializer.Serialize(new
        {
            conversation,
            messages,
            preferences,
            receipts,
            visibility,
            media,
            changes,
            mutations,
            blocks
        });
    }

    string finalStateBefore =
        await FinalReadOnlySnapshotAsync();

    bool allFinalReadRequestsSucceeded = true;

    foreach (string query in new[]
    {
        "?kind=Text",
        "?kind=Image",
        "?kind=Pdf",
        "?kind=Location",
        "?kind=Contact",
        SearchQuery(finalSearchMarker),
        SearchQuery(searchMarker) + "&kind=Text"
    })
    {
        using var firstRead =
            await attachmentSender.GetAsync(
                attachmentHistoryRoute + query);

        using var secondRead =
            await attachmentRecipient.GetAsync(
                attachmentHistoryRoute + query);

        allFinalReadRequestsSucceeded &=
            firstRead.StatusCode == HttpStatusCode.OK &&
            secondRead.StatusCode == HttpStatusCode.OK;
    }

    Check("FSC17 - Read-only filters succeed for both participants",
        allFinalReadRequestsSucceeded);

    string finalStateAfter =
        await FinalReadOnlySnapshotAsync();

    Check("FSC18 - Search leaves SQL conversation state unchanged",
        finalStateBefore == finalStateAfter);

    // Test a synthetic persisted global tombstone.
    // This does not activate a DeleteForEveryone API.

    var finalTombstone =
        await SearchFixtureAsync(
            finalSearchMarker + " TombstoneSecret");

    await using (var tombstoneScope =
        app.Services.CreateAsyncScope())
    {
        var db = tombstoneScope.ServiceProvider
            .GetRequiredService<AppDbContext>();

        int changed =
            await db.Messages
                .Where(item =>
                    item.MessageId ==
                        finalTombstone.MessageId &&
                    item.ConnectionId ==
                        attachmentConnectionId &&
                    item.SenderId == outsiderId)
                .ExecuteUpdateAsync(setters =>
                    setters
                        .SetProperty(
                            item => item.Text,
                            (string?)null)
                        .SetProperty(
                            item => item.PayloadJson,
                            (string?)null)
                        .SetProperty(
                            item => item.DeletedForEveryoneAt,
                            DateTimeOffset.UtcNow));

        Check("FSC19 - Synthetic global tombstone persisted",
            changed == 1);
    }

    var tombstoneNormalHistory =
        await SearchPageAsync(
            attachmentSender,
            attachmentHistoryRoute,
            "?limit=50");

    Check("FSC20 - Normal history preserves redacted tombstone",
        tombstoneNormalHistory.Messages.Any(item =>
            item.MessageId ==
                finalTombstone.MessageId &&
            item.IsDeleted &&
            item.Text == null &&
            item.Attachments.Count == 0));

    var tombstoneSearch =
        await SearchPageAsync(
            attachmentSender,
            attachmentHistoryRoute,
            SearchQuery("TombstoneSecret"));

    Check("FSC21 - Deleted text excluded from search",
        tombstoneSearch.Messages.Count == 0);

    var tombstoneKind =
        await SearchPageAsync(
            attachmentRecipient,
            attachmentHistoryRoute,
            "?kind=Text&limit=50");

    Check("FSC22 - Global tombstone excluded from kind filter",
        !tombstoneKind.Messages.Any(item =>
            item.MessageId ==
                finalTombstone.MessageId));

    // Concurrent search and edit: either authorized
    // serialization order is legal; corrupted results
    // and unexpected HTTP errors are not.

    var finalRaceMessage =
        await SearchFixtureAsync(
            finalSearchMarker + " RaceBefore");

    var finalSearchRace =
        await RunPmRaceAsync(
            () => attachmentSender.GetAsync(
                attachmentHistoryRoute +
                SearchQuery(finalSearchMarker +
                    " RaceBefore")),
            () => attachmentRecipient.PutAsJsonAsync(
                $"/api/v1/connect-me/chat/messages/{finalRaceMessage.MessageId}",
                new
                {
                    content =
                        finalSearchMarker + " RaceAfter",
                    expectedVersion =
                        finalRaceMessage.Version
                }));

    Check("FSC23 - Concurrent search and edit both succeed",
        finalSearchRace.All(item =>
            item.StatusCode == HttpStatusCode.OK));

    var duringEditPage =
        await Read<MessageHistoryPageDto>(
            finalSearchRace[0]);

    Check("FSC24 - Concurrent search returns only consistent visible text",
        duringEditPage.Messages.Count <= 1 &&
        duringEditPage.Messages.All(item =>
            item.MessageId ==
                finalRaceMessage.MessageId &&
            item.Text ==
                finalSearchMarker + " RaceBefore"));

    var afterEditOld =
        await SearchPageAsync(
            attachmentSender,
            attachmentHistoryRoute,
            SearchQuery(finalSearchMarker + " RaceBefore"));

    var afterEditNew =
        await SearchPageAsync(
            attachmentSender,
            attachmentHistoryRoute,
            SearchQuery(finalSearchMarker + " RaceAfter"));

    Check("FSC25 - Search reflects committed edit after race",
        afterEditOld.Messages.Count == 0 &&
        afterEditNew.Messages.Count == 1 &&
        afterEditNew.Messages[0].MessageId ==
            finalRaceMessage.MessageId);

    // Delete Chat must hide older matching content
    // only for the authenticated actor.

    string finalDeleteVersion =
        Convert.ToBase64String(
            (await LoadPreferenceVersionAsync())!);

    using var finalDeleteChat =
        await attachmentSender.PostAsJsonAsync(
            pmRoot + "/delete",
            new
            {
                operationId = Guid.NewGuid(),
                expectedVersion = finalDeleteVersion
            });

    Check("FSC26 - Synthetic Delete Chat succeeds",
        finalDeleteChat.StatusCode == HttpStatusCode.OK);

    var finalDeletedSearch =
        await SearchPageAsync(
            attachmentSender,
            attachmentHistoryRoute,
            SearchQuery(finalSearchMarker));

    Check("FSC27 - Delete Chat hides previous search matches",
        finalDeletedSearch.Messages.Count == 0);

    var finalDeletedLocation =
        await SearchPageAsync(
            attachmentSender,
            attachmentHistoryRoute,
            "?kind=Location");

    var finalDeletedContact =
        await SearchPageAsync(
            attachmentSender,
            attachmentHistoryRoute,
            "?kind=Contact");

    Check("FSC28 - Delete Chat hides older shared items",
        finalDeletedLocation.Messages.Count == 0 &&
        finalDeletedContact.Messages.Count == 0);

    var finalPeerSearch =
        await SearchPageAsync(
            attachmentRecipient,
            attachmentHistoryRoute,
            SearchQuery(finalSearchMarker));

    Check("FSC29 - Delete Chat preserves peer visibility",
        finalPeerSearch.Messages.Any(item =>
            item.MessageId == finalLocation.MessageId) &&
        finalPeerSearch.Messages.Any(item =>
            item.MessageId == finalContact.MessageId));

    var finalIncomingMessage =
        await SearchFixtureAsync(
            finalSearchMarker + " NewIncoming");

    var finalIncomingPage =
        await SearchPageAsync(
            attachmentSender,
            attachmentHistoryRoute,
            SearchQuery(finalSearchMarker));

    Check("FSC30 - Later message becomes searchable without restoring old content",
        finalIncomingPage.Messages.Count == 1 &&
        finalIncomingPage.Messages[0].MessageId ==
            finalIncomingMessage.MessageId);

    File.WriteAllText(
        Path.Combine(
            AppContext.BaseDirectory,
            "ConnectMeSwagger.json"),
        swaggerText);

    Console.WriteLine("===== HTTP AND SIGNALR RUNTIME SUMMARY =====");
    Console.WriteLine($"Total  : {passed}");
    Console.WriteLine($"Passed : {passed}");
    Console.WriteLine("Failed : 0");
}
finally
{
    if (sharedHostStarted)
    {
        if (!sharedHost.HasExited)
            sharedHost.Kill(entireProcessTree: true);

        await sharedHost.WaitForExitAsync();

        Console.WriteLine(
            "Original backend test host: STOPPED");
    }

    Environment.SetEnvironmentVariable(
        "Jwt__SigningKey", null);
}

}
finally
{
    if (fixturesStarted)
    {
        await using var scope =
            app.Services.CreateAsyncScope();

        var db = scope.ServiceProvider
            .GetRequiredService<AppDbContext>();

        if (db.Database.GetDbConnection().Database != database ||
            !string.Equals(
                db.Database.GetDbConnection().DataSource,
                @"(localdb)\MSSQLLocalDB",
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Unsafe cleanup target.");
        }

        var executor =
            new ConnectMeTransactionExecutor(db);

        await executor.ExecuteAsync(async ct =>
        {
            var fixtureUsers = await db.Users
                .Where(item =>
                    fixtureIds.Contains(item.UserId))
                .AsNoTracking()
                .ToListAsync(ct);

            if (fixtureUsers.Any(item =>
                !item.FullName.StartsWith(prefix) ||
                item.Email !=
                    $"{item.UserId:N}@example.invalid"))
            {
                throw new InvalidOperationException(
                    "Non-fixture account detected.");
            }

            var connectionIds = await db.Connections
                .Where(item =>
                    fixtureIds.Contains(item.UserLowId) &&
                    fixtureIds.Contains(item.UserHighId))
                .Select(item => item.ConnectionId)
                .ToListAsync(ct);

            var messageIds = await db.Messages
                .Where(item =>
                    connectionIds.Contains(item.ConnectionId) &&
                    fixtureIds.Contains(item.SenderId))
                .Select(item => item.MessageId)
                .ToListAsync(ct);

            await db.Reports.Where(item =>
                fixtureIds.Contains(item.ReporterId) &&
                fixtureIds.Contains(item.ReportedUserId))
                .ExecuteDeleteAsync(ct);

            await db.MutationOperations.Where(item =>
                fixtureIds.Contains(item.UserId) &&
                connectionIds.Contains(item.ConnectionId))
                .ExecuteDeleteAsync(ct);

            await db.MessageVisibilities.Where(item =>
                fixtureIds.Contains(item.UserId) &&
                messageIds.Contains(item.MessageId))
                .ExecuteDeleteAsync(ct);

            await db.MessageReceipts.Where(item =>
                fixtureIds.Contains(item.RecipientId) &&
                messageIds.Contains(item.MessageId))
                .ExecuteDeleteAsync(ct);

            await db.Attachments.Where(item =>
                fixtureIds.Contains(item.UploaderId) &&
                connectionIds.Contains(item.ConnectionId))
                .ExecuteDeleteAsync(ct);

            await db.ConversationPreferences.Where(item =>
                fixtureIds.Contains(item.UserId) &&
                connectionIds.Contains(item.ConnectionId))
                .ExecuteDeleteAsync(ct);

            await db.ChangeFeeds.Where(item =>
                connectionIds.Contains(item.ConnectionId))
                .ExecuteDeleteAsync(ct);

            await db.Messages.Where(item =>
                messageIds.Contains(item.MessageId))
                .ExecuteDeleteAsync(ct);

            await db.Blocks.Where(item =>
                fixtureIds.Contains(item.BlockerId) &&
                fixtureIds.Contains(item.BlockedId))
                .ExecuteDeleteAsync(ct);

            await db.Connections.Where(item =>
                connectionIds.Contains(item.ConnectionId))
                .ExecuteDeleteAsync(ct);

            await db.ConnectionRequests.Where(item =>
                fixtureIds.Contains(item.SenderId) &&
                fixtureIds.Contains(item.RecipientId))
                .ExecuteDeleteAsync(ct);

            await db.Set<DiscoveryPreference>()
                .Where(item =>
                    fixtureIds.Contains(item.UserId))
                .ExecuteDeleteAsync(ct);

            await db.Set<Profile>().Where(item =>
                fixtureIds.Contains(item.UserId))
                .ExecuteDeleteAsync(ct);

            await db.Set<RefreshSession>().Where(item =>
                fixtureIds.Contains(item.UserId))
                .ExecuteDeleteAsync(ct);

            await db.AccountRestrictions.Where(item =>
                fixtureIds.Contains(item.UserId) &&
                fixtureIds.Contains(item.AdminUserId))
                .ExecuteDeleteAsync(ct);

            await db.Users.Where(item =>
                fixtureIds.Contains(item.UserId))
                .ExecuteDeleteAsync(ct);

            return true;
        });

        bool clean =
            !await db.AccountRestrictions.AnyAsync(item =>
                fixtureIds.Contains(item.UserId) ||
                fixtureIds.Contains(item.AdminUserId)) &&
            !await db.Users.AnyAsync(item =>
                fixtureIds.Contains(item.UserId)) &&

            !await db.Set<RefreshSession>().AnyAsync(item =>
                fixtureIds.Contains(item.UserId)) &&

            !await db.Set<Profile>().AnyAsync(item =>
                fixtureIds.Contains(item.UserId)) &&

            !await db.Set<DiscoveryPreference>().AnyAsync(item =>
                fixtureIds.Contains(item.UserId)) &&

            !await db.Reports.AnyAsync(item =>
                fixtureIds.Contains(item.ReporterId) ||
                fixtureIds.Contains(item.ReportedUserId)) &&

            !await db.Connections.AnyAsync(item =>
                fixtureIds.Contains(item.UserLowId) ||
                fixtureIds.Contains(item.UserHighId)) &&

            !await db.ConnectionRequests.AnyAsync(item =>
                fixtureIds.Contains(item.SenderId) ||
                fixtureIds.Contains(item.RecipientId)) &&

            !await db.Messages.AnyAsync(item =>
                fixtureIds.Contains(item.SenderId)) &&

            !await db.Blocks.AnyAsync(item =>
                fixtureIds.Contains(item.BlockerId) ||
                fixtureIds.Contains(item.BlockedId));

        if (!clean)
            throw new InvalidOperationException(
                "Synthetic fixture cleanup failed.");

        Console.WriteLine(
            "Synthetic fixture cleanup: VERIFIED");
    }

    Environment.SetEnvironmentVariable(
        "Jwt__SigningKey", null);
}

return passed == 343 ? 0 : 1;