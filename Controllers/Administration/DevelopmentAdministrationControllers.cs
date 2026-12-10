using System.Reflection;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.Controllers;

namespace Solo_Mate_backend.Controllers.Administration;

internal sealed class DevelopmentAdministrationControllers : IApplicationFeatureProvider<ControllerFeature>
{
    public void PopulateFeature(IEnumerable<ApplicationPart> parts, ControllerFeature feature)
    {
        Type[] controllers = [typeof(AdminDashboardController), typeof(AdminUsersController),
            typeof(AdminReportsController), typeof(AdminAuditController), typeof(AdminProvidersController),
            typeof(AdminListingsController), typeof(AdminPlacesController), typeof(AdminHelpController),
            typeof(AdminNotificationsController), typeof(AdminAnnouncementsController)];

        foreach (var controller in controllers)
        {
            feature.Controllers.Add(controller.GetTypeInfo());
        }
    }
}
