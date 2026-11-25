using System.Reflection;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.Extensions.DependencyInjection;
using Solo_Mate_backend.Interfaces.Repositories;
using Solo_Mate_backend.Interfaces.Services;
using Solo_Mate_backend.Repositories;

namespace Solo_Mate_backend.Controllers;

public sealed class HomeProfileSettingsDemoFeatureProvider
    : IApplicationFeatureProvider<ControllerFeature>
{
    public void PopulateFeature(
        IEnumerable<ApplicationPart> parts,
        ControllerFeature feature)
    {
        var controller =
            typeof(HomeProfileSettingsController).GetTypeInfo();

        if (!feature.Controllers.Contains(controller))
            feature.Controllers.Add(controller);
    }

    public static void EnsureNoRegistrationConflicts(
        IServiceCollection services)
    {
        Type[] ownedTypes =
        {
            typeof(ProfileRepository),
            typeof(IProfileRepository),
            typeof(IProfileManagementRepository),
            typeof(IProfileService),
            typeof(IProfileManagementService),
            typeof(IUserPreferenceRepository),
            typeof(IUserPreferenceService),
            typeof(IPersonalEmergencyContactRepository),
            typeof(IPersonalEmergencyContactService),
            typeof(IUserInterestRepository),
            typeof(IUserInterestService),
            typeof(ISavedPlaceRepository),
            typeof(ISavedPlaceService),
            typeof(IHomeUpcomingTripsSource),
            typeof(IHomeDashboardService)
        };

        var conflicts = services
            .Where(item => ownedTypes.Contains(item.ServiceType))
            .Select(item => item.ServiceType.Name)
            .Distinct()
            .ToArray();

        if (conflicts.Length > 0)
            throw new InvalidOperationException(
                "Existing module registrations: " +
                string.Join(", ", conflicts));
    }
}
