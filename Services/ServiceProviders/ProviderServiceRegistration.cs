using Microsoft.Extensions.DependencyInjection;
using Solo_Mate_backend.Interfaces.Repositories.ServiceProviders;
using Solo_Mate_backend.Interfaces.Services.ServiceProviders;
using Solo_Mate_backend.Repositories.ServiceProviders;

namespace Solo_Mate_backend.Services.ServiceProviders;

public static class ProviderServiceRegistration
{
    public static IServiceCollection AddServiceProviderModule(
        this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddScoped<
            IProviderAccountRepository,
            ProviderAccountRepository>();

        services.AddScoped<
            IProviderAccountService,
            ProviderAccountService>();

        return services;
    }
}
