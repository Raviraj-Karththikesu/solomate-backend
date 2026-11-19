using Microsoft.Extensions.DependencyInjection;

namespace SoloMate.Modules.ServiceProviders.Presentation;

public static class DependencyInjection
{
    public static IServiceCollection AddServiceProvidersPresentation(
        this IServiceCollection services)
    {
        return services;
    }
}

