using System.Reflection;
using Microsoft.OpenApi.Models;
using SoloMate.Api.Configuration;
using SoloMate.Api.ExceptionHandling;
using SoloMate.BuildingBlocks.Infrastructure.Persistence;

namespace SoloMate.Api.Extensions;

public static class FoundationServiceCollectionExtensions
{
    private const string BearerScheme = "Bearer";

    public static IServiceCollection AddSoloMateFoundation(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddExceptionHandler<GlobalExceptionHandler>();
        services.AddProblemDetails();
        services.AddDatabaseFoundation(configuration);
        services.AddSoloMateCors(configuration);
        services.AddSoloMateSwagger(configuration);
        services.AddHealthChecks()
            .AddCheck("self", () => Microsoft.Extensions.Diagnostics.HealthChecks.HealthCheckResult.Healthy(),
                tags: ["live", "ready"]);

        return services;
    }

    private static IServiceCollection AddSoloMateCors(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        CorsOptions corsOptions = configuration.GetSection(CorsOptions.SectionName).Get<CorsOptions>()
            ?? new CorsOptions();

        services.AddCors(options => options.AddPolicy(CorsOptions.PolicyName, policy =>
        {
            if (corsOptions.AllowedOrigins.Length > 0)
            {
                policy.WithOrigins(corsOptions.AllowedOrigins)
                    .AllowAnyHeader()
                    .AllowAnyMethod();

                if (corsOptions.AllowCredentials)
                {
                    policy.AllowCredentials();
                }
            }
            else
            {
                policy.SetIsOriginAllowed(_ => false);
            }
        }));

        return services;
    }

    private static IServiceCollection AddSoloMateSwagger(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        SwaggerOptions swaggerOptions = configuration.GetSection(SwaggerOptions.SectionName).Get<SwaggerOptions>()
            ?? new SwaggerOptions();

        services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc(swaggerOptions.Version, new OpenApiInfo
            {
                Title = swaggerOptions.Title,
                Version = swaggerOptions.Version,
                Description = swaggerOptions.Description
            });

            options.AddSecurityDefinition(BearerScheme, new OpenApiSecurityScheme
            {
                Name = "Authorization",
                Description = "Enter a JWT bearer token.",
                In = ParameterLocation.Header,
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT"
            });

            options.AddSecurityRequirement(new OpenApiSecurityRequirement
            {
                [new OpenApiSecurityScheme
                {
                    Reference = new OpenApiReference
                    {
                        Type = ReferenceType.SecurityScheme,
                        Id = BearerScheme
                    }
                }] = []
            });

            string xmlFile = $"{Assembly.GetExecutingAssembly().GetName().Name}.xml";
            string xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFile);
            if (File.Exists(xmlPath))
            {
                options.IncludeXmlComments(xmlPath);
            }
        });

        return services;
    }
}
