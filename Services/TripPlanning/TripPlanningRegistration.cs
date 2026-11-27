using System;
using Microsoft.Extensions.DependencyInjection;
using Solo_Mate_backend.Interfaces.Repositories;
using Solo_Mate_backend.Interfaces.Services;
using Solo_Mate_backend.Repositories;
using Solo_Mate_backend.Services;

namespace Solo_Mate_backend.Services.TripPlanning;

public static class TripPlanningRegistration
{
    // Called only by the lead during centralized integration.
    // The host must register AppDbContext and authentication.
    // This method does not activate [NonController] controllers.
    public static IServiceCollection AddTripPlanningModule(
        this IServiceCollection services,
        TripWritePolicy writePolicy,
        TripLifecyclePolicy lifecyclePolicy,
        SchedulingOptions schedulingOptions)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(writePolicy);
        ArgumentNullException.ThrowIfNull(lifecyclePolicy);
        ArgumentNullException.ThrowIfNull(schedulingOptions);

        services.AddSingleton(writePolicy);
        services.AddSingleton(lifecyclePolicy);
        services.AddSingleton(schedulingOptions);

        // Live routing is not approved. Tests may replace this registration.
        services.AddScoped<IRoutingService, UnavailableTripRoutingService>();

        services.AddScoped<IAttractionRepository, AttractionRepository>();
        services.AddScoped<IPublicRouteLocationRepository, PublicRouteLocationRepository>();
        services.AddScoped<ITripRepository, TripRepository>();
        services.AddScoped<ITripWriteCatalogueRepository, TripWriteCatalogueRepository>();
        services.AddScoped<ITripWriteRepository, TripWriteRepository>();
        services.AddScoped<ITripLifecycleRepository, TripLifecycleRepository>();

        services.AddScoped<IAttractionService, AttractionService>();
        services.AddScoped<ITripPlanningCaller, TripPlanningCaller>();
        services.AddScoped<IRoutePlanningService, RoutePlanningService>();
        services.AddScoped<TripWriteValidator>();
        services.AddScoped<TripWritePlanFactory>();
        services.AddScoped<TripWriteSchedulingService>();
        services.AddScoped<TripStopEditPlanner>();
        services.AddScoped<ITripService, TripService>();
        services.AddScoped<ITripLifecycleService, TripLifecycleService>();
        services.AddScoped<ITripStopService, TripStopService>();

        return services;
    }
}
