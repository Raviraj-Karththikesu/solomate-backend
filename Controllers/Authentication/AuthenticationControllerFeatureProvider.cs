using System.Reflection;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.Controllers;

namespace Solo_Mate_backend.Controllers.Authentication;

// Registers AuthController only when the host explicitly opts in.
// AuthController keeps [NonController], so an unmodified host never exposes it.
public sealed class AuthenticationControllerFeatureProvider(bool enabled)
    : IApplicationFeatureProvider<ControllerFeature>
{
    private static readonly TypeInfo Controller = typeof(AuthController).GetTypeInfo();

    public void PopulateFeature(IEnumerable<ApplicationPart> parts, ControllerFeature feature)
    {
        feature.Controllers.Remove(Controller);
        if (enabled) feature.Controllers.Add(Controller);
    }
}
