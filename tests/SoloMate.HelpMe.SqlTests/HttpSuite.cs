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
using Solo_Mate_backend.Controllers.HelpMe;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.Enums;
using Solo_Mate_backend.Services.HelpMe.Application;

namespace SoloMate.HelpMe.SqlTests;

/// <summary>Loopback Kestrel host with the real HelpMe module, real DB and a per-run synthetic signing key.</summary>
internal static class HttpSuite
{
    private const string Issuer = "solomate-helpme-tests";
    private const string Audience = "solomate-helpme-tests-api";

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
        builder.Services.AddSignalR(); // live tracking notifies the hub
        builder.Services.AddControllers().ConfigureApplicationPartManager(m =>
        {
            m.ApplicationParts.Clear();
            m.ApplicationParts.Add(new AssemblyPart(typeof(HelpMeController).Assembly));
            m.FeatureProviders.Add(new HelpMeControllerFeatureProvider(true));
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

        string Token(Guid user, string role) => new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = Issuer, Audience = Audience, Expires = DateTime.UtcNow.AddMinutes(10),
            Claims = new Dictionary<string, object> { ["sub"] = user.ToString("D"), ["role"] = role },
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256)
        });
        HttpRequestMessage Send(HttpMethod method, string path, string? token, object? body = null)
        {
            var message = new HttpRequestMessage(method, path);
            if (token is not null) message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            if (body is not null) message.Content = JsonContent.Create(body);
            return message;
        }

        var traveler = await seed.UserAsync("http-traveler");
        var provider = await seed.UserAsync("http-provider", UserRole.ServiceProvider);
        var travelerToken = Token(traveler, "TRAVELER");

        var anonymous = await client.SendAsync(Send(HttpMethod.Get, "/api/v1/help-requests/mine", null));
        check(anonymous.StatusCode == HttpStatusCode.Unauthorized, "HTTP anonymous request -> 401");
        var wrongRole = await client.SendAsync(Send(HttpMethod.Get, "/api/v1/help-requests/mine", Token(provider, "SERVICE_PROVIDER")));
        check(wrongRole.StatusCode == HttpStatusCode.Forbidden, "HTTP SERVICE_PROVIDER role -> 403");

        var categories = await client.SendAsync(Send(HttpMethod.Get, "/api/v1/help/categories", travelerToken));
        check(categories.StatusCode == HttpStatusCode.OK &&
              (await categories.Content.ReadAsStringAsync()).Contains("DIRECTIONS"), "HTTP categories served from approved configuration");

        var invalid = await client.SendAsync(Send(HttpMethod.Post, "/api/v1/help-requests", travelerToken, new
        {
            categoryCode = "MEDICAL", urgency = "NORMAL", details = "Need some help near the station please.",
            locationSharingConsent = false, idempotencyKey = "http-invalid-1"
        }));
        var invalidBody = await invalid.Content.ReadAsStringAsync();
        check(invalid.StatusCode == HttpStatusCode.BadRequest &&
              invalid.Content.Headers.ContentType?.MediaType == "application/problem+json" &&
              invalidBody.Contains("VALIDATION_FAILED") && invalidBody.Contains("INVALID_CATEGORY"),
            "HTTP invalid category -> 400 problem+json with field code");

        var created = await client.SendAsync(Send(HttpMethod.Post, "/api/v1/help-requests", travelerToken, new
        {
            categoryCode = "DIRECTIONS", urgency = "URGENT", details = "Lost near the railway station, need directions.",
            locationLabel = "Railway station area", latitude = 9.6615, longitude = 80.0255,
            locationCapturedAt = clock.GetUtcNow().AddSeconds(-5), locationSharingConsent = true,
            idempotencyKey = "http-create-1"
        }));
        check(created.StatusCode == HttpStatusCode.Created && created.Headers.Location is not null, $"HTTP create -> 201 with Location ({(int)created.StatusCode} {await created.Content.ReadAsStringAsync()})");
        using var json = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        var requestId = json.RootElement.GetProperty("requestId").GetGuid();
        var version = json.RootElement.GetProperty("version").GetString();

        var detail = await client.SendAsync(Send(HttpMethod.Get, $"/api/v1/help-requests/{requestId}", Token(provider, "TRAVELER")));
        check(detail.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden,
            "HTTP forged traveler role for a provider account is rejected by the database actor check");

        var duplicate = await client.SendAsync(Send(HttpMethod.Post, "/api/v1/help-requests", travelerToken, new
        {
            categoryCode = "DIRECTIONS", urgency = "NORMAL", details = "Another request while one is active.",
            latitude = 9.6615, longitude = 80.0255, locationCapturedAt = clock.GetUtcNow().AddSeconds(-5),
            locationSharingConsent = true, idempotencyKey = "http-create-2"
        }));
        check(duplicate.StatusCode == HttpStatusCode.Conflict &&
              (await duplicate.Content.ReadAsStringAsync()).Contains("ACTIVE_REQUEST_EXISTS"), "HTTP second active request -> 409");

        var events = await client.SendAsync(Send(HttpMethod.Get, $"/api/v1/help-requests/{requestId}/events", travelerToken));
        check(events.StatusCode == HttpStatusCode.OK, "HTTP events feed for owner -> 200");

        var cancel = await client.SendAsync(Send(HttpMethod.Post, $"/api/v1/help-requests/{requestId}/cancel", travelerToken,
            new { reason = "No longer needed", expectedVersion = version, idempotencyKey = "http-cancel-1" }));
        check(cancel.StatusCode == HttpStatusCode.OK && (await cancel.Content.ReadAsStringAsync()).Contains("\"status\":7"),
            "HTTP cancel -> 200 CANCELLED");

        var badStatus = await client.SendAsync(Send(HttpMethod.Patch, $"/api/v1/assignments/{Guid.NewGuid()}/status", travelerToken,
            new { status = "TELEPORTED", expectedVersion = "AAAAAAAAAAA=", idempotencyKey = "http-status-1" }));
        check(badStatus.StatusCode == HttpStatusCode.BadRequest, "HTTP unknown assignment status -> 400");

        var emergency = await client.SendAsync(Send(HttpMethod.Get, "/api/v1/emergency-contacts?country=LK", travelerToken));
        check(emergency.StatusCode == HttpStatusCode.ServiceUnavailable, "HTTP emergency directory -> 503 until verified data is approved");

        using var swagger = JsonDocument.Parse(await client.GetStringAsync("/swagger/v1/swagger.json"));
        var paths = swagger.RootElement.GetProperty("paths").EnumerateObject().Select(p => p.Name).ToHashSet();
        foreach (var path in new[]
                 {
                     "/api/v1/help/categories", "/api/v1/emergency-contacts", "/api/v1/help-requests",
                     "/api/v1/help-requests/mine", "/api/v1/help-requests/{requestId}", "/api/v1/help-requests/{requestId}/cancel",
                     "/api/v1/help-requests/{requestId}/complete", "/api/v1/help-requests/{requestId}/feedback",
                     "/api/v1/help-requests/{requestId}/helpers", "/api/v1/help-requests/{requestId}/events",
                     "/api/v1/helpers/helping-mode", "/api/v1/helpers/availability", "/api/v1/helpers/skills",
                     "/api/v1/help-offers/mine", "/api/v1/help-offers/{offerId}", "/api/v1/help-offers/{offerId}/accept",
                     "/api/v1/help-offers/{offerId}/decline", "/api/v1/assignments/{assignmentId}",
                     "/api/v1/assignments/{assignmentId}/status", "/api/v1/assignments/{assignmentId}/withdraw"
                 })
            check(paths.Contains(path), "Swagger documents " + path);
        await app.StopAsync();
    }
}
