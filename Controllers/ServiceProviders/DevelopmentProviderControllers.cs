using System.Reflection;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.Controllers;

namespace Solo_Mate_backend.Controllers.ServiceProviders;

public sealed class DevelopmentProviderControllers
    : IApplicationFeatureProvider<ControllerFeature>
{
    public void PopulateFeature(
        IEnumerable<ApplicationPart> parts,
        ControllerFeature feature)
    {
        Type[] controllers =
        {
            typeof(ProviderController),
            typeof(ServiceCategoriesController),
            typeof(ProviderAssetsController),
            typeof(LocalLensController)
        };

        foreach (var controller in controllers)
        {
            var info = controller.GetTypeInfo();

            if (!feature.Controllers.Contains(info))
            {
                feature.Controllers.Add(info);
            }
        }
    }
}
