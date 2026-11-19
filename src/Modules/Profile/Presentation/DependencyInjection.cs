using Microsoft.Extensions.DependencyInjection;

namespace SoloMate.Modules.Profile.Presentation;

public static class DependencyInjection
{
    public static IServiceCollection AddProfilePresentation(
        this IServiceCollection services)
    {
        return services;
    }
}

