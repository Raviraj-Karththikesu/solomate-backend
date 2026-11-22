using Solo_Mate_backend.Interfaces.Repositories;
using Solo_Mate_backend.Interfaces.Services;
using Solo_Mate_backend.Repositories;

namespace Solo_Mate_backend.Services.Administration;

public static class AdministrationRegistration
{
    public static IServiceCollection AddAdministration(this IServiceCollection services, AdminReportScope reportScope)
    {
        services.AddSingleton(reportScope);
        services.AddScoped<IAdminDashboardRepository, AdminDashboardRepository>();
        services.AddScoped<IAdminDashboardService, AdminDashboardService>();
        services.AddScoped<IAdminUserRepository, AdminUserRepository>();
        services.AddScoped<IAdminUserService, AdminUserService>();
        services.AddScoped<IAdminAuditRepository, AdminAuditRepository>();
        services.AddScoped<IAdminAuditService, AdminAuditService>();
        services.AddScoped<IAdminReportRepository, AdminReportRepository>();
        services.AddScoped<IAdminReportService, AdminReportService>();
        services.AddScoped<IAdminProviderRepository, AdminProviderRepository>();
        services.AddScoped<IAdminProviderService, AdminProviderService>();
        return services;
    }
}
