using Microsoft.Extensions.DependencyInjection;

namespace SoloMate.Modules.TripPlanning.Presentation;

public static class DependencyInjection
{
    public static IServiceCollection AddTripPlanningPresentation(
        this IServiceCollection services)
    {
        return services;
    }
}

