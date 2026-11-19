using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace SoloMate.Modules.HelpMe.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddHelpMeInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        return services;
    }
}

