using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.Controllers;

namespace Solo_Mate_backend.Services.TripPlanning;

// Registered after the default MVC controller provider. Keep all existing
// [NonController] markers so an unmodified host cannot activate these APIs.
public sealed class TripPlanningControllerFeatureProvider(bool enabled)
    : IApplicationFeatureProvider<ControllerFeature>
{
    private static readonly string[] ControllerNames =
    [
        "AttractionsController", "TripsController",
        "TripLifecycleController", "TripStopsController"
    ];

    public void PopulateFeature(IEnumerable<ApplicationPart> parts, ControllerFeature feature)
    {
        var candidates = typeof(TripPlanningControllerFeatureProvider).Assembly.DefinedTypes
            .Where(t => ControllerNames.Contains(t.Name, StringComparer.Ordinal)
                && t.Namespace is string ns
                && (ns == "Solo_Mate_backend.Controllers" ||
                    ns.StartsWith("Solo_Mate_backend.Controllers.", StringComparison.Ordinal))
                && typeof(ControllerBase).IsAssignableFrom(t.AsType()))
            .ToArray();

        // Explicitly remove these controllers in both modes, even if someone
        // accidentally removes [NonController] in a later source change.
        for (int i = feature.Controllers.Count - 1; i >= 0; i--)
        {
            if (candidates.Contains(feature.Controllers[i]))
                feature.Controllers.RemoveAt(i);
        }

        if (!enabled) return;

        if (candidates.Length != ControllerNames.Length ||
            ControllerNames.Any(name => candidates.Count(t => t.Name == name) != 1))
            throw new InvalidOperationException("Trip Planning controller set is incomplete or ambiguous.");

        foreach (var controller in candidates)
        {
            if (!controller.IsPublic || controller.IsAbstract || controller.ContainsGenericParameters ||
                !controller.IsDefined(typeof(NonControllerAttribute), inherit: true) ||
                !controller.IsDefined(typeof(AuthorizeAttribute), inherit: true) ||
                controller.IsDefined(typeof(AllowAnonymousAttribute), inherit: true) ||
                controller.GetMethods(BindingFlags.Public | BindingFlags.Instance)
                    .Any(m => m.IsDefined(typeof(AllowAnonymousAttribute), inherit: true)))
            {
                throw new InvalidOperationException("Unsafe Trip Planning controller configuration.");
            }

            feature.Controllers.Add(controller);
        }
    }
}
