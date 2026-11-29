using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Solo_Mate_backend.Controllers.Notifications;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.Services.HelpMe.Application;
using Solo_Mate_backend.Services.Notifications.Application;

namespace SoloMate.Notifications.SqlTests;

internal static class HttpSuite
{
    private const string Issuer = "solomate-notification-tests";
    private const string Audience = "solomate-notification-tests-api";

    public static async Task RunAsync(string connection, ManualClock clock, Seeder seed, Action<bool, string> check)
    {
        var key = new SymmetricSecurityKey(RandomNumberGenerator.GetBytes(32));
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Development" });
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Configuration.AddInMemoryCollection(Fixture.Settings);
        builder.Services.AddSingleton<TimeProvider>(clock);
        builder.Services.AddDbContext<AppDbContext>(o => o.UseSqlServer(connection));
        builder.Services.AddHelpMeModule(builder.Configuration, builder.Environment);
        builder.Services.AddNotificationsModule(builder.Configuration, builder.Environment);
        builder.Services.AddControllers().ConfigureApplicationPartManager(m =>
        {
            m.ApplicationParts.Clear();
            m.ApplicationParts.Add(new AssemblyPart(typeof(NotificationsController).Assembly));
            m.FeatureProviders.Add(new NotificationsControllerFeatureProvider(true));
        });
        builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
        {
            o.MapInboundClaims = false;
            o.TokenValidationParameters = new TokenValidationParameters
            {
                ValidIssuer = Issuer, ValidAudience = Audience, IssuerSigningKey = key,
                NameClaimType = "sub", RoleClaimType = "role", ClockSkew = TimeSpan.Zero
            };
        });
        builder.Services.AddAuthorization();
        builder.Services.AddEndpointsApiExplorer();
        builder.Services.AddSwaggerGen();
        await using var app = builder.Build();
        app.UseSwagger();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        await app.StartAsync();
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        using var client = new HttpClient { BaseAddress = new Uri(address) };

        string Token(Guid user, Guid? session, string role = "TRAVELER")
        {
            var claims = new Dictionary<string, object> { ["sub"] = user.ToString("D"), ["role"] = role };
            if (session is Guid sid) claims["sid"] = sid.ToString("D");
            return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
            {
                Issuer = Issuer, Audience = Audience, Expires = DateTime.UtcNow.AddMinutes(10), Claims = claims,
                SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256)
            });
        }
        HttpRequestMessage Send(HttpMethod method, string path, string? token, object? body = null)
        {
            var message = new HttpRequestMessage(method, path);
            if (token is not null) message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            if (body is not null) message.Content = JsonContent.Create(body);
            return message;
        }

        var user = await seed.UserAsync("http-user");
        var token = Token(user.Id, user.Session);

        check((await client.SendAsync(Send(HttpMethod.Get, "/api/v1/me/notifications", null))).StatusCode == HttpStatusCode.Unauthorized,
            "HTTP anonymous -> 401");
        check((await client.SendAsync(Send(HttpMethod.Get, "/api/v1/me/notifications", Token(user.Id, user.Session, "SERVICE_PROVIDER")))).StatusCode ==
              HttpStatusCode.Forbidden, "HTTP wrong role -> 403");
        check((await client.SendAsync(Send(HttpMethod.Get, "/api/v1/me/notifications", Token(user.Id, null)))).StatusCode == HttpStatusCode.Forbidden,
            "HTTP token without session id -> 403");
        check((await client.SendAsync(Send(HttpMethod.Get, "/api/v1/me/notifications", Token(user.Id, Guid.NewGuid())))).StatusCode == HttpStatusCode.Forbidden,
            "HTTP revoked/unknown session -> 403");

        var inbox = await client.SendAsync(Send(HttpMethod.Get, "/api/v1/me/notifications?filter=all&limit=20", token));
        var inboxBody = await inbox.Content.ReadAsStringAsync();
        check(inbox.StatusCode == HttpStatusCode.OK && inboxBody.Contains("\"unreadCount\":0"), "HTTP empty inbox -> 200 with unreadCount");
        var badFilter = await client.SendAsync(Send(HttpMethod.Get, "/api/v1/me/notifications?filter=everything", token));
        check(badFilter.StatusCode == HttpStatusCode.BadRequest && badFilter.Content.Headers.ContentType?.MediaType == "application/problem+json",
            "HTTP invalid filter -> 400 problem+json");
        var badLimit = await client.SendAsync(Send(HttpMethod.Get, "/api/v1/me/notifications?limit=51", token));
        check(badLimit.StatusCode == HttpStatusCode.BadRequest, "HTTP limit above 50 -> 400");

        var missing = await client.SendAsync(Send(HttpMethod.Patch, $"/api/v1/me/notifications/{Guid.NewGuid()}/read", token));
        check(missing.StatusCode == HttpStatusCode.NotFound, "HTTP mark-read unknown id -> 404");

        var prefs = await client.SendAsync(Send(HttpMethod.Get, "/api/v1/me/notification-preferences", token));
        using var prefsJson = JsonDocument.Parse(await prefs.Content.ReadAsStringAsync());
        var version = prefsJson.RootElement.GetProperty("version").GetInt32();
        var stale = await client.SendAsync(Send(HttpMethod.Put, "/api/v1/me/notification-preferences", token,
            new { pushEnabled = true, connectMePush = true, chatPush = true, helpMePush = true, version = version + 5 }));
        check(stale.StatusCode == HttpStatusCode.Conflict && (await stale.Content.ReadAsStringAsync()).Contains("PREFERENCE_VERSION_CONFLICT"),
            "HTTP stale preference version -> 409");
        var update = await client.SendAsync(Send(HttpMethod.Put, "/api/v1/me/notification-preferences", token,
            new { pushEnabled = false, connectMePush = true, chatPush = true, helpMePush = true, version }));
        check(update.StatusCode == HttpStatusCode.OK, "HTTP preference update -> 200");
        var missingField = await client.SendAsync(Send(HttpMethod.Put, "/api/v1/me/notification-preferences", token,
            new { pushEnabled = false, version = version + 1 }));
        check(missingField.StatusCode == HttpStatusCode.BadRequest, "HTTP preference update missing required flags -> 400");

        var device = await client.SendAsync(Send(HttpMethod.Put, "/api/v1/me/devices/http-install-1", token,
            new { token = "synthetic-http-token", platform = "android" }));
        check(device.StatusCode == HttpStatusCode.OK && (await device.Content.ReadAsStringAsync()).Contains("\"active\":true"), "HTTP device register -> 200");
        var deactivate = await client.SendAsync(Send(HttpMethod.Delete, "/api/v1/me/devices/http-install-1", token));
        var again = await client.SendAsync(Send(HttpMethod.Delete, "/api/v1/me/devices/http-install-1", token));
        check(deactivate.StatusCode == HttpStatusCode.NoContent && again.StatusCode == HttpStatusCode.NoContent, "HTTP device deactivate is idempotent 204");

        var badBoundary = await client.SendAsync(Send(HttpMethod.Post, "/api/v1/me/notifications/read-all", token, new { readAllBoundary = "not-a-signed-token" }));
        check(badBoundary.StatusCode == HttpStatusCode.BadRequest, "HTTP malformed read-all boundary -> 400");

        using var swagger = JsonDocument.Parse(await client.GetStringAsync("/swagger/v1/swagger.json"));
        var paths = swagger.RootElement.GetProperty("paths").EnumerateObject().Select(p => p.Name).ToHashSet();
        foreach (var path in new[]
                 {
                     "/api/v1/me/devices/{installationId}", "/api/v1/me/notifications", "/api/v1/me/notifications/{notificationId}/read",
                     "/api/v1/me/notifications/read-all", "/api/v1/me/notifications/{notificationId}/target", "/api/v1/me/notification-preferences"
                 })
            check(paths.Contains(path), "Swagger documents " + path);
        check(!paths.Any(p => p.Contains("send", StringComparison.OrdinalIgnoreCase)), "no public send-notification endpoint");
        await app.StopAsync();
    }
}
