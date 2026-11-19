using Microsoft.Extensions.DependencyInjection;

namespace SoloMate.Modules.HelpMe.Presentation;

public static class DependencyInjection
{
    public static IServiceCollection AddHelpMePresentation(
        this IServiceCollection services)
    {
        return services;
    }
}

