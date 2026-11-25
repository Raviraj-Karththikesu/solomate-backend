using Microsoft.Extensions.DependencyInjection;
using Solo_Mate_backend.Interfaces.Repositories;
using Solo_Mate_backend.Interfaces.Services;
using Solo_Mate_backend.Repositories;

namespace Solo_Mate_backend.Services;

public static class HomeProfileSettingsRegistration
{
    // Proposed registration only.
    // Do not invoke until approved by the project lead.
    public static IServiceCollection AddHomeProfileSettings(
        this IServiceCollection services)
    {
        services.AddScoped<ProfileRepository>();

        services.AddScoped<IProfileRepository>(
            provider => provider.GetRequiredService<ProfileRepository>());

        services.AddScoped<IProfileManagementRepository>(
            provider => provider.GetRequiredService<ProfileRepository>());

        services.AddScoped<IProfileService, ProfileService>();

        services.AddScoped<
            IProfileManagementService,
            ProfileManagementService>();

        services.AddScoped<
            IUserPreferenceRepository,
            UserPreferenceRepository>();

        services.AddScoped<
            IUserPreferenceService,
            UserPreferenceService>();

        services.AddScoped<
            IPersonalEmergencyContactRepository,
            PersonalEmergencyContactRepository>();

        services.AddScoped<
            IPersonalEmergencyContactService,
            PersonalEmergencyContactService>();

        services.AddScoped<
            IUserInterestRepository,
            UserInterestRepository>();

        services.AddScoped<
            IUserInterestService,
            UserInterestService>();

        services.AddScoped<
            ISavedPlaceRepository,
            SavedPlaceRepository>();

        services.AddScoped<
            ISavedPlaceService,
            SavedPlaceService>();

        // Upcoming trips remain unavailable until the
        // approved Trip Planning integration is supplied.
        services.AddScoped<
            IHomeUpcomingTripsSource,
            UnavailableHomeUpcomingTripsSource>();

        services.AddScoped<
            IHomeDashboardService,
            HomeDashboardService>();

        return services;
    }
}
