using Microsoft.Extensions.DependencyInjection.Extensions;
using Solo_Mate_backend.Interfaces.Repositories.HelpMe;
using Solo_Mate_backend.Interfaces.Services.HelpMe;
using Solo_Mate_backend.Repositories.HelpMe;
using Solo_Mate_backend.Services.HelpMe.Configuration;

namespace Solo_Mate_backend.Services.HelpMe.Application;

/// <summary>
/// HelpMe module composition. Fail-closed: requires Development, the
/// centralized JWT runtime and an approved category/urgency list
/// (lead decision D-HM-01). The host must also opt in to the controllers.
/// </summary>
public static class HelpMeServiceRegistration
{
    public static IServiceCollection AddHelpMeModule(this IServiceCollection services, IConfiguration configuration,
        IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        if (!environment.IsDevelopment() || !configuration.GetValue<bool>("Jwt:Enabled"))
            throw new InvalidOperationException("HelpMe requires the approved Development JWT runtime.");

        var categories = ReadCodes(configuration.GetSection("HelpMe:Categories"), maximumLength: 50, "categories");
        var urgencies = ReadCodes(configuration.GetSection("HelpMe:Urgencies"), maximumLength: 30, "urgencies");
        var producer = configuration.GetValue<bool>("Notifications:Enabled") &&
                       configuration.GetValue<bool>("Notifications:HelpMeProducerEnabled");

        var options = new HelpMeModuleOptions(categories, urgencies, HelpMeMatchingDefaults.Create(configuration), producer);
        services.AddSingleton(options);
        services.TryAddSingleton(TimeProvider.System);

        services.TryAddScoped<IHelpMeUnitOfWork, HelpMeUnitOfWork>();
        services.TryAddScoped<IHelpRequestRepository, HelpRequestRepository>();
        services.TryAddScoped<IHelpOfferRepository, HelpOfferRepository>();
        services.TryAddScoped<IHelpAssignmentRepository, HelpAssignmentRepository>();
        services.TryAddScoped<IHelperAvailabilityRepository, HelperAvailabilityRepository>();
        services.TryAddScoped<IHelpStatusHistoryRepository, HelpStatusHistoryRepository>();
        services.TryAddScoped<IHelpFeedbackRepository, HelpFeedbackRepository>();
        services.TryAddScoped<IHelperEligibilityRepository, HelperEligibilityRepository>();
        services.TryAddScoped<IHelpEmergencyDirectoryRepository, UnavailableHelpEmergencyDirectoryRepository>();
        services.TryAddScoped<IHelpMeLifecycleRepository, HelpMeLifecycleRepository>();
        services.TryAddScoped<IHelpIdempotencyRepository, HelpIdempotencyRepository>();

        if (producer) services.TryAddScoped<IHelpNotificationOutbox, HelpMeNotificationOutbox>();
        else services.TryAddScoped<IHelpNotificationOutbox, DisabledHelpNotificationOutbox>();

        services.TryAddScoped<HelpMeOperationRunner>();
        services.TryAddSingleton<Solo_Mate_backend.Services.HelpMe.Tracking.HelpTrackingStore>();
        services.TryAddScoped<Solo_Mate_backend.Services.HelpMe.Tracking.IHelpTrackingService,
            Solo_Mate_backend.Services.HelpMe.Tracking.HelpTrackingService>();
        services.TryAddScoped<IHelpMatchingCoordinator, HelpMatchingCoordinator>();
        services.TryAddScoped<IHelpCancellationService, HelpCancellationService>();
        services.TryAddScoped<IHelpRequestService, HelpRequestService>();
        services.TryAddScoped<IHelpOfferService, HelpOfferService>();
        services.TryAddScoped<IHelpAssignmentService, HelpAssignmentService>();
        services.TryAddScoped<IHelpFeedbackService, HelpFeedbackService>();
        services.TryAddScoped<IHelperDiscoveryService, HelperDiscoveryService>();
        services.TryAddScoped<IHelpingModeService, HelpingModeService>();
        services.TryAddScoped<IHelperSkillService, HelperSkillService>();
        services.TryAddScoped<IHelpRequestTimelineService, HelpRequestTimelineService>();
        services.TryAddScoped<IHelpEmergencyDirectoryService, HelpEmergencyDirectoryService>();
        services.TryAddSingleton<IHelpMeReferenceService, HelpMeReferenceService>();

        if (configuration.GetValue<bool>("HelpMe:MatchingWorker:Enabled"))
            services.AddHostedService<HelpMeMatchingWorker>();
        return services;
    }

    private static IReadOnlyList<string> ReadCodes(IConfigurationSection section, int maximumLength, string name)
    {
        var codes = section.Get<string[]>() ?? Array.Empty<string>();
        if (codes.Length == 0 ||
            codes.Any(c => string.IsNullOrWhiteSpace(c) || c.Length > maximumLength || c != c.Trim() ||
                           !c.All(ch => char.IsAsciiLetterUpper(ch) || char.IsAsciiDigit(ch) || ch == '_')) ||
            codes.Distinct(StringComparer.Ordinal).Count() != codes.Length)
            throw new InvalidOperationException($"Approved HelpMe {name} are not configured.");
        return Array.AsReadOnly(codes);
    }
}
