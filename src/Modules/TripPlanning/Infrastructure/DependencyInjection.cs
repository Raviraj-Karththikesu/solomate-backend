using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace SoloMate.Modules.TripPlanning.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddTripPlanningInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        return services;
    }
}

