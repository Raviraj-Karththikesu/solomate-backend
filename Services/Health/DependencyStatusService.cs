using Solo_Mate_backend.Interfaces.Services;
using Solo_Mate_backend.Interfaces.Services.Authentication;
using Solo_Mate_backend.Interfaces.Services.Notifications;
using Solo_Mate_backend.Interfaces.Services.ServiceProviders;
using Solo_Mate_backend.Services.Authentication;
using Solo_Mate_backend.Services.TripPlanning;

namespace Solo_Mate_backend.Services.Health;

public sealed record DependencyStatus(string Name, string State);

/// <summary>
/// Reports whether optional external integrations are registered and configured.
/// States only ("NotRegistered", "NotConfigured", "Configured"): never endpoints, keys,
/// connection strings or exception text. Optional integrations do not affect readiness.
/// </summary>
public sealed class DependencyStatusService(IServiceProvider services)
{
    public const string NotRegistered = "NotRegistered";
    public const string NotConfigured = "NotConfigured";
    public const string Configured = "Configured";

    public IReadOnlyList<DependencyStatus> GetOptionalDependencies()
    {
        string State<T>(Func<T, bool> isConfigured) where T : class
        {
            try
            {
                var instance = services.GetService<T>();
                return instance is null ? NotRegistered : isConfigured(instance) ? Configured : NotConfigured;
            }
            catch (InvalidOperationException)
            {
                // A module that is not enabled may leave dependencies unresolvable.
                return NotRegistered;
            }
        }

        return new[]
        {
            new DependencyStatus("routing", State<IRoutingService>(r => r is not UnavailableTripRoutingService)),
            new DependencyStatus("places", State<IPlaceDetailsProvider>(_ => true)),
            new DependencyStatus("push", State<IPushNotificationSender>(p => p.IsConfigured)),
            new DependencyStatus("email", State<IEmailDeliveryService>(e => e is not UnconfiguredEmailDeliveryService)),
            new DependencyStatus("providerFileStorage", State<IProviderFileStorage>(s => s.IsConfigured)),
            new DependencyStatus("providerFileScanner", State<IProviderFileScanner>(s => s.IsConfigured))
        };
    }
}
