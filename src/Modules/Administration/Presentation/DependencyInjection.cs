using Microsoft.Extensions.DependencyInjection;

namespace SoloMate.Modules.Administration.Presentation;

public static class DependencyInjection
{
    public static IServiceCollection AddAdministrationPresentation(
        this IServiceCollection services)
    {
        return services;
    }
}

