using Microsoft.Extensions.DependencyInjection.Extensions;
using Solo_Mate_backend.Interfaces.Services;

namespace Solo_Mate_backend.Services.TripPlanning.GoogleMaps;

/// <summary>
/// Opt-in Google Maps Platform integration for Trip Planning. Call after
/// AddTripPlanningModule. With GoogleMaps:Routes:Enabled the Unavailable routing
/// default is replaced by GoogleRoutesService; with GoogleMaps:Places:Enabled an
/// IPlaceDetailsProvider is registered. Enabling either without an API key fails at
/// startup. Nothing here activates billing or creates credentials.
/// </summary>
public static class GoogleMapsRegistration
{
    public static IServiceCollection AddGoogleMapsIntegration(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        var routes = configuration.GetValue<bool>("GoogleMaps:Routes:Enabled");
        var places = configuration.GetValue<bool>("GoogleMaps:Places:Enabled");
        if (!routes && !places) return services;

        var key = configuration["GoogleMaps:ApiKey"];
        if (string.IsNullOrWhiteSpace(key) || key.Length < 20 || key.Any(char.IsWhiteSpace))
            throw new InvalidOperationException("An approved Google Maps API key is not configured.");
        var seconds = configuration.GetValue<int?>("GoogleMaps:TimeoutSeconds") ?? 20;   // matches the existing routing adapter
        if (seconds is < 1 or > 60) throw new InvalidOperationException("Google Maps timeout must be 1-60 seconds.");
        var language = configuration["GoogleMaps:LanguageCode"] ?? "en";
        var region = configuration["GoogleMaps:RegionCode"] ?? "LK";
        if (language.Length is < 2 or > 10 || region.Length != 2 || !region.All(char.IsAsciiLetterUpper))
            throw new InvalidOperationException("Google Maps language/region configuration is invalid.");

        services.AddSingleton(new GoogleMapsOptions(key.Trim(), TimeSpan.FromSeconds(seconds), language, region));
        services.TryAddSingleton(TimeProvider.System);
        // Dual-stack fallback: a dead IPv6 (or IPv4) path must not consume the request budget.
        var ipv4Only = configuration.GetValue<bool>("GoogleMaps:IPv4Only");
        services.AddHttpClient(GoogleMapsOptions.HttpClientName)
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
            {
                ConnectCallback = (context, token) => DualStackConnector.ConnectAsync(context, token, ipv4Only),
                PooledConnectionLifetime = TimeSpan.FromMinutes(5)
            });
        if (routes) services.Replace(ServiceDescriptor.Scoped<IRoutingService, GoogleRoutesService>());
        if (places) services.TryAddScoped<IPlaceDetailsProvider, GooglePlacesService>();
        return services;
    }
}
