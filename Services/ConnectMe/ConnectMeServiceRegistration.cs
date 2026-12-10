using Solo_Mate_backend.Data;
using System.Reflection;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.OpenApi.Models;
using Solo_Mate_backend.Controllers.ConnectMe;
using Solo_Mate_backend.Interfaces.Repositories.ConnectMe;
using Solo_Mate_backend.Interfaces.Services.ConnectMe;
using Solo_Mate_backend.Repositories.ConnectMe;
using Solo_Mate_backend.Repositories.ConnectMe.Transactions;
using Solo_Mate_backend.Services.ConnectMe.Policies;
using Solo_Mate_backend.Services.ConnectMe.Security;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace Solo_Mate_backend.Services.ConnectMe;

public static class ConnectMeServiceRegistration
{
    public static IServiceCollection AddConnectMeModule(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        if (!environment.IsDevelopment() ||
            !configuration.GetValue<bool>("Jwt:Enabled"))
        {
            throw new InvalidOperationException(
                "Connect Me requires approved Development JWT runtime.");
        }

        var encoded =
            configuration["ConnectMe:CursorSigningKey"];

        if (string.IsNullOrWhiteSpace(encoded))
            throw new InvalidOperationException(
                "Connect Me cursor configuration is required.");

        byte[] key;

        try
        {
            key = Convert.FromBase64String(encoded);
        }
        catch (FormatException)
        {
            throw new InvalidOperationException(
                "Invalid Connect Me cursor configuration.");
        }

        if (key.Length < 32)
            throw new InvalidOperationException(
                "Invalid Connect Me cursor configuration.");

        services.TryAddSingleton(
            new ConnectMeCursorProtector(key));

        // Photo and PDF attachments: limits from ConnectMe:Attachments (off when absent).
        services.TryAddSingleton(
            ChatAttachmentPolicy.FromConfiguration(configuration));
        services.TryAddScoped<IChatAttachmentService, ChatAttachmentService>();

        services.TryAddScoped<
            Solo_Mate_backend.Interfaces.Repositories.ConnectMe.IDiscoveryPreferenceRepository,
            Solo_Mate_backend.Repositories.ConnectMe.DiscoveryPreferenceRepository>();

        services.TryAddScoped<
            ConnectMeDiscoveryProjectionRepository>();

        services.TryAddSingleton<TripMatchConsentStore>();
        services.TryAddScoped<TripMatchService>();
        services.TryAddSingleton<NearMeConsentStore>();
        services.TryAddScoped<NearMeService>();

        services.TryAddScoped<
            ConnectMeDiscoveryRelationshipRepository>();

        services.TryAddScoped<
            ConnectMeDiscoveryOrderingPolicy>();

        services.TryAddScoped<
            ConnectMeDiscoveryApplicationService>();

        services.TryAddScoped<
            ConnectMeDiscoveryResponseService>();

        var notificationProducerEnabled =
            configuration.GetValue<bool>("Notifications:Enabled") &&
            configuration.GetValue<bool>("Notifications:ConnectMeProducerEnabled");

        services.TryAddScoped<ConnectMeConnectionLifecycleRepository>(
            sp => new ConnectMeConnectionLifecycleRepository(
                sp.GetRequiredService<AppDbContext>(),
                notificationProducerEnabled));

        services.TryAddScoped<
            ConnectMeBlockLifecycleRepository>();

        services.TryAddScoped<
            ConnectMeBlockApplicationService>();

        services.TryAddScoped<
            ConnectMeRelationshipService>();

        services.TryAddScoped<
            ConnectMeTravelerReportRepository>();

        services.TryAddScoped<
            ITravelerReportRepository>(
                sp => sp.GetRequiredService<
                    ConnectMeTravelerReportRepository>());

        services.TryAddScoped<
            ConnectMeTravelerReportService>();

        services.TryAddScoped<
            IConnectMeQueryRepository,
            ConnectMeQueryRepository>();

        services.TryAddScoped<ConnectMeMessagePersistenceRepository>(
            sp => new ConnectMeMessagePersistenceRepository(
                sp.GetRequiredService<AppDbContext>(),
                notificationProducerEnabled));

        services.TryAddScoped<
            ConnectMeMessageReceiptRepository>();

        services.TryAddScoped<
            IConnectMePersonalMutationRepository,
            ConnectMePersonalMutationRepository>();

        services.TryAddScoped<
            IChangeFeedRepository,
            ConnectMeChangeFeedRepository>();

        services.TryAddScoped<
            IAttachmentRepository,
            ConnectMeAttachmentRepository>();

        services.TryAddScoped<
            IConnectMeService, ConnectMeService>();

        services.TryAddScoped<
            IMessageService, ConnectMeMessageService>();

        services.TryAddSingleton<
            ConnectMeSignalRRegistry>();

        services.TryAddScoped<
            ConnectMeSignalRPublisher>();

        services.TryAddScoped<Support.SupportChatService>();
        services.TryAddScoped<Solo_Mate_backend.Services.ServiceProviders.ProviderChatService>();
        services.TryAddSingleton<NearMeLiveStore>();
        services.TryAddSingleton<NearMeMeetingStore>();

        return services;
    }

    public static IMvcBuilder AddConnectMeControllers(
        this IMvcBuilder mvc)
    {
        return mvc.ConfigureApplicationPartManager(parts =>
        {
            parts.FeatureProviders.Add(
                new ConnectMeControllerFeatureProvider());
        });
    }
}

public sealed class ConnectMeControllerFeatureProvider :
    IApplicationFeatureProvider<ControllerFeature>
{
    public void PopulateFeature(
        IEnumerable<ApplicationPart> parts,
        ControllerFeature feature)
    {
        TypeInfo[] controllers =
        [
            typeof(ConnectMeController).GetTypeInfo(),
            typeof(NearMeMeetingController).GetTypeInfo(),
            typeof(NearMeLiveController).GetTypeInfo(),
            typeof(ConnectMeMessagesController).GetTypeInfo(),
            typeof(SupportChatController).GetTypeInfo(),
            typeof(AdminSupportChatController).GetTypeInfo(),
            typeof(Solo_Mate_backend.Controllers.ServiceProviders.LocalLensChatController).GetTypeInfo(),
            typeof(Solo_Mate_backend.Controllers.ServiceProviders.ProviderChatController).GetTypeInfo()
        ];

        foreach (var controller in controllers)
        {
            if (!feature.Controllers.Contains(controller))
                feature.Controllers.Add(controller);
        }
    }
}

public sealed class ConnectMeSwaggerOperationFilter :
    IOperationFilter
{
    public void Apply(
        OpenApiOperation operation,
        OperationFilterContext context)
    {
        if (context.MethodInfo.DeclaringType !=
                typeof(ConnectMeController) &&
            context.MethodInfo.DeclaringType != typeof(NearMeMeetingController) &&
            context.MethodInfo.DeclaringType != typeof(NearMeLiveController) &&
            context.MethodInfo.DeclaringType != typeof(ConnectMeMessagesController) &&
            context.MethodInfo.DeclaringType != typeof(SupportChatController) &&
            context.MethodInfo.DeclaringType != typeof(AdminSupportChatController))
        {
            return;
        }

        operation.Security ??=
            new List<OpenApiSecurityRequirement>();

        operation.Security.Add(
            new OpenApiSecurityRequirement
            {
                [
                    new OpenApiSecurityScheme
                    {
                        Reference = new OpenApiReference
                        {
                            Type = ReferenceType.SecurityScheme,
                            Id = "ConnectMeBearer"
                        }
                    }
                ] = Array.Empty<string>()
            });
    }
}