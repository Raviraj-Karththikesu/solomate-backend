using Microsoft.Extensions.DependencyInjection;

namespace SoloMate.Modules.Authentication.Presentation;

public static class DependencyInjection
{
    public static IServiceCollection AddAuthenticationPresentation(
        this IServiceCollection services)
    {
        return services;
    }
}

