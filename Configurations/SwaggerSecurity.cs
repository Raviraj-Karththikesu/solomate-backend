using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace Solo_Mate_backend.Configurations;

/// <summary>
/// Documents the centralized JWT bearer scheme for every module. Operations that require
/// authorization get a security requirement plus 401/403 responses; anonymous operations
/// stay open. Operations already carrying a module-specific requirement (Connect Me) are left
/// as they are. Documentation only: this never changes authorization behaviour.
/// </summary>
public static class SwaggerSecurity
{
    public const string SchemeName = "Bearer";

    public static IServiceCollection AddSoloMateSwaggerSecurity(this IServiceCollection services)
    {
        services.AddSingleton<IConfigureOptions<SwaggerGenOptions>, ConfigureSwaggerSecurity>();
        return services;
    }

    private sealed class ConfigureSwaggerSecurity : IConfigureOptions<SwaggerGenOptions>
    {
        public void Configure(SwaggerGenOptions options)
        {
            options.AddSecurityDefinition(SchemeName, new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http, Scheme = "bearer", BearerFormat = "JWT",
                Description = "Access token from POST /api/auth/login or /api/auth/refresh. Send as: Authorization: Bearer <token>."
            });
            options.OperationFilter<AuthorizeOperationFilter>();
        }
    }
}

public sealed class AuthorizeOperationFilter : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        var method = context.MethodInfo;
        var type = method.DeclaringType;
        var anonymous = method.IsDefined(typeof(AllowAnonymousAttribute), true) ||
                        (type?.IsDefined(typeof(AllowAnonymousAttribute), true) ?? false);
        var authorize = method.GetCustomAttributes<AuthorizeAttribute>(true)
            .Concat(type?.GetCustomAttributes<AuthorizeAttribute>(true) ?? Enumerable.Empty<AuthorizeAttribute>()).ToList();
        if (anonymous || authorize.Count == 0) return;

        if (operation.Security is not { Count: > 0 })
        {
            operation.Security = new List<OpenApiSecurityRequirement>
            {
                new()
                {
                    [new OpenApiSecurityScheme
                    {
                        Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = SwaggerSecurity.SchemeName }
                    }] = Array.Empty<string>()
                }
            };
        }

        operation.Responses.TryAdd("401", new OpenApiResponse { Description = "Missing, expired or revoked access token." });
        var roles = authorize.Select(a => a.Roles).Where(r => !string.IsNullOrWhiteSpace(r)).Distinct().ToList();
        operation.Responses.TryAdd("403", new OpenApiResponse
        {
            Description = roles.Count == 0 ? "Account not permitted." : "Requires role: " + string.Join(" / ", roles) + "."
        });
    }
}
