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

        services.AddScoped<ILocalLensRepository, LocalLensRepository>();

        services.AddScoped<global::Solo_Mate_backend.Interfaces.Repositories.ServiceProviders.IProviderProfileRepository, global::Solo_Mate_backend.Repositories.ServiceProviders.ProviderProfileRepository>();
        services.AddScoped<global::Solo_Mate_backend.Interfaces.Repositories.ServiceProviders.IProviderListingRepository, global::Solo_Mate_backend.Repositories.ServiceProviders.ProviderListingRepository>();
        services.AddScoped<global::Solo_Mate_backend.Interfaces.Repositories.ServiceProviders.IServiceCategoryRepository, global::Solo_Mate_backend.Repositories.ServiceProviders.ServiceCategoryRepository>();
        services.AddScoped<global::Solo_Mate_backend.Interfaces.Repositories.ServiceProviders.IProviderDashboardRepository, global::Solo_Mate_backend.Repositories.ServiceProviders.ProviderDashboardRepository>();
        services.AddScoped<global::Solo_Mate_backend.Interfaces.Repositories.ServiceProviders.IProviderDocumentRepository, global::Solo_Mate_backend.Repositories.ServiceProviders.ProviderDocumentRepository>();
        services.AddScoped<global::Solo_Mate_backend.Interfaces.Repositories.ServiceProviders.IProviderMediaRepository, global::Solo_Mate_backend.Repositories.ServiceProviders.ProviderMediaRepository>();
        services.AddScoped<global::Solo_Mate_backend.Interfaces.Repositories.ServiceProviders.IProviderProfileMutationRepository, global::Solo_Mate_backend.Repositories.ServiceProviders.ProviderProfileMutationRepository>();
        services.AddScoped<global::Solo_Mate_backend.Interfaces.Repositories.ServiceProviders.IProviderListingMutationRepository, global::Solo_Mate_backend.Repositories.ServiceProviders.ProviderListingMutationRepository>();
        services.AddScoped<global::Solo_Mate_backend.Interfaces.Services.ServiceProviders.IProviderProfileService, global::Solo_Mate_backend.Services.ServiceProviders.ProviderProfileService>();
        services.AddScoped<global::Solo_Mate_backend.Interfaces.Services.ServiceProviders.IProviderListingService, global::Solo_Mate_backend.Services.ServiceProviders.ProviderListingService>();
        services.AddScoped<global::Solo_Mate_backend.Interfaces.Services.ServiceProviders.IServiceCategoryService, global::Solo_Mate_backend.Services.ServiceProviders.ServiceCategoryService>();
        services.AddScoped<global::Solo_Mate_backend.Interfaces.Services.ServiceProviders.IProviderDashboardService, global::Solo_Mate_backend.Services.ServiceProviders.ProviderDashboardService>();
        services.AddScoped<global::Solo_Mate_backend.Interfaces.Services.ServiceProviders.IProviderDocumentService, global::Solo_Mate_backend.Services.ServiceProviders.ProviderDocumentService>();
        services.AddScoped<global::Solo_Mate_backend.Interfaces.Services.ServiceProviders.IProviderMediaService, global::Solo_Mate_backend.Services.ServiceProviders.ProviderMediaService>();

        // Media/document uploads: fail closed (no storage, no file policy) until
        // AddProviderAssetUploads is called with approved configuration.
        ProviderAssetRegistration.AddProviderAssetDefaults(services);

        return services;
    }
}
