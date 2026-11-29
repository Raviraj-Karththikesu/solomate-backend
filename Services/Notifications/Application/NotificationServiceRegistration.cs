using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Solo_Mate_backend.BackgroundServices;
using Solo_Mate_backend.Interfaces.Repositories.Notifications;
using Solo_Mate_backend.Interfaces.Services.Notifications;
using Solo_Mate_backend.Repositories.Notifications;
using Solo_Mate_backend.Services.Notifications.Policies;
using Solo_Mate_backend.Services.Notifications.Security;

namespace Solo_Mate_backend.Services.Notifications.Application;

/// <summary>
/// Notifications module composition. Requires Development and the centralized JWT runtime.
/// The push transport stays unconfigured (no sends) unless an approved
/// IPushNotificationSender is registered before this call.
/// </summary>
public static class NotificationServiceRegistration
{
    public static IServiceCollection AddNotificationsModule(this IServiceCollection services, IConfiguration configuration,
        IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        if (!environment.IsDevelopment() || !configuration.GetValue<bool>("Jwt:Enabled"))
            throw new InvalidOperationException("Notifications require the approved Development JWT runtime.");

        services.AddDataProtection();
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<DeviceTokenProtector>();
        services.TryAddSingleton<INotificationBoundaryService, NotificationBoundaryService>();
        services.TryAddSingleton<IPushNotificationSender, UnconfiguredPushNotificationSender>();

        services.TryAddScoped<INotificationAccountRepository, NotificationAccountRepository>();
        services.TryAddScoped<INotificationPreferenceRepository, NotificationPreferenceRepository>();
        services.TryAddScoped<INotificationRepository, NotificationRepository>();
        services.TryAddScoped<INotificationTargetRepository, NotificationTargetRepository>();
        services.TryAddScoped<IDeviceRegistrationRepository, DeviceRegistrationRepository>();
        services.TryAddScoped<INotificationOutboxRepository, NotificationOutboxRepository>();
        services.TryAddScoped<INotificationDeliveryRepository, NotificationDeliveryRepository>();

        services.TryAddScoped<NotificationAccountPolicy>();
        services.TryAddScoped<NotificationAccessPolicy>();
        services.TryAddScoped<NotificationPreferencePolicy>();
        services.TryAddScoped<NotificationDeliveryPolicy>();
        services.TryAddScoped<NotificationEventPolicy>();
        services.TryAddScoped<DeviceRegistrationPolicy>();

        services.TryAddScoped<INotificationService, NotificationService>();
        services.TryAddScoped<INotificationPreferenceService, NotificationPreferenceService>();
        services.TryAddScoped<IDeviceRegistrationService, DeviceRegistrationService>();
        services.TryAddScoped<INotificationEventService, NotificationEventService>();
        services.TryAddScoped<INotificationDeliveryService, NotificationDeliveryService>();

        if (configuration.GetValue<bool>("Notifications:Worker:Enabled"))
        {
            // Cadence and batch size are operational decisions: required, never defaulted.
            var seconds = configuration.GetValue<int?>("Notifications:Worker:PollSeconds");
            var batch = configuration.GetValue<int?>("Notifications:Worker:BatchSize");
            if (seconds is not (>= 1 and <= 60) || batch is not (>= 1 and <= 500))
                throw new InvalidOperationException("Approved notification worker cadence is not configured.");
            services.AddSingleton(new NotificationWorkerOptions(TimeSpan.FromSeconds(seconds.Value), batch.Value));
            services.AddSingleton<NotificationWorker>();
            services.AddHostedService(sp => sp.GetRequiredService<NotificationWorker>());
        }
        return services;
    }
}
