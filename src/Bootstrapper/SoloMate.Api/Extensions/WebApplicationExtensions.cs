using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using SoloMate.Api.Configuration;
using SoloMate.Api.HealthChecks;

namespace SoloMate.Api.Extensions;

public static class WebApplicationExtensions
{
    public static WebApplication UseSoloMateFoundation(this WebApplication app)
    {
        app.UseExceptionHandler();
        app.UseHttpsRedirection();
        app.UseCors(CorsOptions.PolicyName);
        app.UseAuthorization();

        app.MapHealthChecks("/health/live", new HealthCheckOptions
        {
            Predicate = registration => registration.Tags.Contains("live"),
            ResponseWriter = HealthCheckResponseWriter.WriteAsync
        });

        app.MapHealthChecks("/health/ready", new HealthCheckOptions
        {
            Predicate = registration => registration.Tags.Contains("ready"),
            ResponseWriter = HealthCheckResponseWriter.WriteAsync
        });

        return app;
    }
}
