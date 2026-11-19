using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace SoloMate.Modules.ConnectMe.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddConnectMeInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        return services;
    }
}

