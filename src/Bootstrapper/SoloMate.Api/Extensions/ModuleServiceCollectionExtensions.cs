using SoloMate.Modules.Administration.Infrastructure;
using SoloMate.Modules.Administration.Presentation;
using SoloMate.Modules.Authentication.Infrastructure;
using SoloMate.Modules.Authentication.Presentation;
using SoloMate.Modules.ConnectMe.Infrastructure;
using SoloMate.Modules.ConnectMe.Presentation;
using SoloMate.Modules.HelpMe.Infrastructure;
using SoloMate.Modules.HelpMe.Presentation;
using SoloMate.Modules.Notifications.Infrastructure;
using SoloMate.Modules.Notifications.Presentation;
using SoloMate.Modules.Profile.Infrastructure;
using SoloMate.Modules.Profile.Presentation;
using SoloMate.Modules.ServiceProviders.Infrastructure;
using SoloMate.Modules.ServiceProviders.Presentation;
using SoloMate.Modules.TripPlanning.Infrastructure;
using SoloMate.Modules.TripPlanning.Presentation;

namespace SoloMate.Api.Extensions;

public static class ModuleServiceCollectionExtensions
{
    public static IServiceCollection AddSoloMateModules(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddAuthenticationInfrastructure(configuration);
        services.AddAuthenticationPresentation();
        services.AddTripPlanningInfrastructure(configuration);
        services.AddTripPlanningPresentation();
        services.AddConnectMeInfrastructure(configuration);
        services.AddConnectMePresentation();
        services.AddHelpMeInfrastructure(configuration);
        services.AddHelpMePresentation();
        services.AddProfileInfrastructure(configuration);
        services.AddProfilePresentation();
        services.AddNotificationsInfrastructure(configuration);
        services.AddNotificationsPresentation();
        services.AddAdministrationInfrastructure(configuration);
        services.AddAdministrationPresentation();
        services.AddServiceProvidersInfrastructure(configuration);
        services.AddServiceProvidersPresentation();

        return services;
    }
}
