using Microsoft.Extensions.DependencyInjection;

namespace SoloMate.Modules.Notifications.Presentation;

public static class DependencyInjection
{
    public static IServiceCollection AddNotificationsPresentation(
        this IServiceCollection services)
    {
        return services;
    }
}

