using Solo_Mate_backend.Interfaces.Repositories;
using Solo_Mate_backend.Interfaces.Services;
using Solo_Mate_backend.Repositories;

namespace Solo_Mate_backend.Services.Administration;

public static class AdministrationRegistration
{
    public static IServiceCollection AddAdministration(this IServiceCollection services, AdminReportScope reportScope,
        AccountStatusPolicy? accountStatus = null)
    {
        services.AddSingleton(reportScope);
        services.AddSingleton(accountStatus ?? new AccountStatusPolicy());
        services.AddScoped<IAdminDashboardRepository, AdminDashboardRepository>();
        services.AddScoped<IAdminDashboardService, AdminDashboardService>();
        services.AddScoped<IAdminUserRepository, AdminUserRepository>();
        services.AddScoped<IAdminUserService, AdminUserService>();
        services.AddScoped<IAdminAccountStatusRepository, AdminAccountStatusRepository>();
        services.AddScoped<IAdminAccountStatusService, AdminAccountStatusService>();
        services.AddScoped<IAdminAccountAuditRepository, AdminAuditRepository>();
        services.AddScoped<IAdminAuditRepository>(p => p.GetRequiredService<IAdminAccountAuditRepository>());
        services.AddScoped<IAdminAuditService, AdminAuditService>();
        services.AddScoped<IAdminReportRepository, AdminReportRepository>();
        services.AddScoped<IAdminReportService, AdminReportService>();
        services.AddScoped<IAdminProviderRepository, AdminProviderRepository>();
        services.AddScoped<IAdminProviderService, AdminProviderService>();
        services.AddScoped<IAdminListingRepository, AdminListingRepository>();
        services.AddScoped<IAdminListingService, AdminListingService>();
        services.AddSingleton(p =>
            new Policies.AdminCategoryPolicy(
                p.GetService<IConfiguration>()?
                    .GetSection("Administration:ApprovedCategorySlugs")
                    .Get<string[]>() ?? Array.Empty<string>()));
        services.AddScoped<IAdminCategoryRepository, AdminCategoryRepository>();
        services.AddScoped<IAdminCategoryService, AdminCategoryService>();
        services.AddScoped<IAdminPlaceService, AdminPlaceService>();
        services.AddScoped<IAdminHelpService, AdminHelpService>();
        services.AddScoped<IAdminNotificationService, AdminNotificationService>();
        services.AddScoped<IAdminAnnouncementService, AdminAnnouncementService>();
        return services;
    }
}
