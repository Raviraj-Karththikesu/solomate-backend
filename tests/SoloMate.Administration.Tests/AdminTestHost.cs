using System.Reflection;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Solo_Mate_backend.Controllers;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.Middleware;
using Solo_Mate_backend.Services.Administration;
using Solo_Mate_backend.Services.Authentication;

namespace SoloMate.Administration.Tests;

internal sealed class AdminTestControllers : IApplicationFeatureProvider<ControllerFeature>
{
    internal static readonly Type[] Controllers = [typeof(AdminUsersController), typeof(AdminDashboardController),
        typeof(AdminAuditController), typeof(AdminReportsController), typeof(AdminProvidersController)];

    public void PopulateFeature(IEnumerable<ApplicationPart> parts, ControllerFeature feature)
    {
        feature.Controllers.Clear();
        foreach (var type in Controllers) feature.Controllers.Add(type.GetTypeInfo());
    }
}

internal static class AdminTestHost
{
    public static async Task<WebApplication> StartAsync(string database)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Development" });
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddDbContext<AppDbContext>(o => o.UseSqlServer(database));
        builder.Services.AddAdministration(new AdminReportScope(["TestApprovedOrigin"]));

        AddTestJwt(builder.Services);

        var mvc = builder.Services.AddControllers().AddApplicationPart(typeof(AdminReportsController).Assembly);
        var production = new ControllerFeature();
        mvc.PartManager.PopulateFeature(production);
        Program.Check(!production.Controllers.Any(t => AdminTestControllers.Controllers.Contains(t.AsType())),
            "production MVC discovery excludes administration controllers");

        mvc.ConfigureApplicationPartManager(m => m.FeatureProviders.Add(new AdminTestControllers()));
        builder.Services.AddEndpointsApiExplorer();
        builder.Services.AddSwaggerGen();
        builder.Services.AddAuthorization();
        var app = builder.Build();
        app.UseMiddleware<ExceptionMiddleware>();
        app.UseSwagger();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        await app.StartAsync();
        return app;
    }

    internal static void AddTestJwt(IServiceCollection services, string? signingKey = null)
    {
        var prefix = "SOLOMATE_ADMIN_TEST_" + Guid.NewGuid().ToString("N") + "_";
        Environment.SetEnvironmentVariable(prefix + "Jwt__SigningKey", signingKey ?? Convert.ToBase64String(RandomNumberGenerator.GetBytes(64)));
        try
        {
            var settings = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Issuer"] = "admin-test", ["Jwt:Audience"] = "admin-test-api"
            }).AddEnvironmentVariables(prefix).Build();
            // Run the same internal composition method as Program.cs without changing assembly visibility.
            var registration = typeof(AuthConstants).Assembly.GetType(
                "Solo_Mate_backend.Services.Authentication.AuthenticationServiceRegistration", throwOnError: true)!;
            registration.GetMethod("AddJwtSecurityFoundation", BindingFlags.NonPublic | BindingFlags.Static)!
                .Invoke(null, [services, settings]);
        }
        finally { Environment.SetEnvironmentVariable(prefix + "Jwt__SigningKey", null); }
    }
}
