
using Solo_Mate_backend.Configurations;
using Solo_Mate_backend.Controllers.Administration;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.Hubs;
using Solo_Mate_backend.Interfaces.Repositories;
using Solo_Mate_backend.Interfaces.Services;
using Solo_Mate_backend.Middleware;
using Solo_Mate_backend.Repositories;
using Solo_Mate_backend.Services;
using Solo_Mate_backend.Services.Administration;
using Solo_Mate_backend.Services.Authentication;
using Solo_Mate_backend.Services.TripPlanning;
using Solo_Mate_backend.Services.ConnectMe;
using Microsoft.OpenApi.Models;
using Microsoft.Extensions.DependencyInjection.Extensions;

using Solo_Mate_backend.Controllers.ServiceProviders;
using Solo_Mate_backend.Services.ServiceProviders;

var builder = WebApplication.CreateBuilder(args);

// Controllers and SignalR
var mvc = builder.Services.AddControllers();
var tripPlanningEnabled = builder.Configuration.GetValue<bool>("TripPlanning:Enabled");

mvc.ConfigureApplicationPartManager(manager =>
    manager.FeatureProviders.Add(
        new TripPlanningControllerFeatureProvider(tripPlanningEnabled)));
builder.Services.AddSignalR();

// CORS (P-12): explicit origin allowlist from `Cors:AllowedOrigins:{n}`. When unset,
// Development keeps the Angular dev server and other environments allow no origins.
// Each entry must be an exact http(s) origin (no wildcard or path).
var corsOrigins = builder.Configuration
    .GetSection("Cors:AllowedOrigins")
    .Get<string[]>() is { Length: > 0 } configuredOrigins
        ? configuredOrigins
        : builder.Environment.IsDevelopment()
            ? ["http://localhost:4200"]
            : [];

foreach (var origin in corsOrigins)
{
    if (!Uri.TryCreate(origin, UriKind.Absolute, out var originUri) ||
        (originUri.Scheme != Uri.UriSchemeHttp && originUri.Scheme != Uri.UriSchemeHttps) ||
        origin.Contains('*') ||
        originUri.GetLeftPart(UriPartial.Authority) != origin.TrimEnd('/'))
    {
        throw new InvalidOperationException(
            "Cors:AllowedOrigins entries must be exact http(s) origins.");
    }
}

builder.Services.AddCors(options =>
{
    options.AddPolicy("SoloMateCors", policy =>
    {
        policy
            .WithOrigins(corsOrigins.Select(o => o.TrimEnd('/')).ToArray())
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

// Shared database and foundation services
builder.Services.AddDatabaseConfiguration(builder.Configuration);

builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<IUserService, UserService>();

// Centralized JWT security foundation.
// Explicit opt-in for controlled development testing.
var jwtEnabled = builder.Configuration.GetValue<bool>("Jwt:Enabled");

// Development-only shared catalogue for the module database guards (see LocalRuntimeDatabase).
var localRuntimeDatabase = Solo_Mate_backend.Configurations.LocalRuntimeDatabase.Resolve(
    builder.Configuration, builder.Environment.IsDevelopment());

// Development-only opt-in hosted database (see HostedDatabase); unset by default.
Solo_Mate_backend.Configurations.HostedDatabase.Configure(
    builder.Configuration, builder.Environment.IsDevelopment());

if (jwtEnabled)
{
    if (!builder.Environment.IsDevelopment())
    {
        throw new InvalidOperationException(
            "JWT runtime activation is currently approved only for development.");
    }

    builder.Services.AddJwtSecurityFoundation(
        builder.Configuration);

    // P-1: public authentication API (fails closed without OTP secret,
    // password blocklist and the full rate-limit rule set).
    if (builder.Configuration.GetValue<bool>("Authentication:ApiEnabled"))
    {
        // Optional SMTP email and the Development-only breach-check opt-out must be
        // registered first so they replace the module's fail-closed defaults.
        builder.Services.AddAuthenticationOptionalProviders(builder.Configuration, builder.Environment);
        builder.Services.AddAuthenticationApiModule(builder.Configuration);
        mvc.ConfigureApplicationPartManager(manager =>
            manager.FeatureProviders.Add(
                new Solo_Mate_backend.Controllers.Authentication.AuthenticationControllerFeatureProvider(true)));
    }
}

if (builder.Configuration.GetValue<bool>("PackChecker:Enabled"))
{
    if (!builder.Environment.IsDevelopment() || !jwtEnabled)
        throw new InvalidOperationException("Pack Checker requires Development and centralized JWT.");

    builder.Services.TryAddSingleton<TimeProvider>(TimeProvider.System);
    builder.Services.AddScoped(_ => Solo_Mate_backend.PackChecker.Persistence.PackCheckerDbContext.Open(
        builder.Configuration.GetConnectionString("SoloMate")!));
    builder.Services.AddScoped<IPackCheckerRepository, PackCheckerRepository>();
    builder.Services.AddScoped<IPackCheckerService, Solo_Mate_backend.Services.PackChecker.PackCheckerService>();
    mvc.ConfigureApplicationPartManager(parts => parts.FeatureProviders.Add(
        new Solo_Mate_backend.Controllers.PackCheckerFeatureProvider()));
}

// Trip Planning stays dormant unless explicitly enabled for an approved local test.
if (tripPlanningEnabled)
{
    TripPlanningRuntimeGuard.ValidateConfiguration(
        builder.Environment, builder.Configuration, jwtEnabled);

    builder.Services.AddTripPlanningModule(
        TripPlanningApprovedPolicies.CreateWritePolicy(),
        TripPlanningApprovedPolicies.CreateLifecyclePolicy(),
        TripPlanningApprovedPolicies.CreateSchedulingOptions());

    // P-7: Google Routes / Places. No-op unless GoogleMaps:*:Enabled; requires an API key.
    Solo_Mate_backend.Services.TripPlanning.GoogleMaps.GoogleMapsRegistration
        .AddGoogleMapsIntegration(builder.Services, builder.Configuration);
}

// Connect Me: explicitly enabled Development integration only.
var connectMeEnabled =
    builder.Configuration.GetValue<bool>("ConnectMe:Enabled");

if (connectMeEnabled)
{
    if (!builder.Environment.IsDevelopment() || !jwtEnabled)
    {
        throw new InvalidOperationException(
            "Connect Me requires Development and centralized JWT.");
    }

    builder.Services.AddConnectMeModule(
        builder.Configuration,
        builder.Environment);

    mvc.AddConnectMeControllers();
}

var administrationEnabled = builder.Configuration.GetValue<bool>("Administration:Enabled");
if (administrationEnabled)
{
    if (!builder.Environment.IsDevelopment() || !jwtEnabled)
    {
        throw new InvalidOperationException(
            "Administration requires Development and the centralized JWT runtime.");
    }

    var origins = builder.Configuration.GetSection("Administration:ApprovedReportOrigins").Get<string[]>();
    builder.Services.AddSingleton(new AdministrationDatabaseGuard(builder.Configuration));
    builder.Services.AddAdministration(new AdminReportScope(origins ?? []), new AccountStatusPolicy(
        builder.Configuration.GetValue<bool>("Administration:RestorationProvenanceApproved")));
    mvc.ConfigureApplicationPartManager(parts =>
        {
            parts.FeatureProviders.Add(new DevelopmentAdministrationControllers());
            parts.FeatureProviders.Add(new DevelopmentCategoryControllers());
        });
}

// Explicit opt-in for isolated provider development.
var serviceProvidersEnabled =
    builder.Configuration.GetValue<bool>(
        "ServiceProviders:Enabled");

if (serviceProvidersEnabled)
{
    ProviderDatabaseGuard.RequireActivation(
        builder.Environment.IsDevelopment(),
        jwtEnabled);

    var providerGuard = new ProviderDatabaseGuard(
        builder.Configuration,
        localRuntimeDatabase);

    providerGuard.ValidateConnection(
        builder.Configuration.GetConnectionString("SoloMate")
            ?? string.Empty);

    builder.Services.AddSingleton(providerGuard);
    builder.Services.AddServiceProviderModule();

    // P-9: upload policy (no-op without ServiceProviders:Uploads; uploads then fail closed).
    builder.Services.AddProviderAssetUploads(builder.Configuration);

    // Development only: local-disk provider file storage so the image flow can be run locally.
    // Production storage is a separate, still-open decision (B-6).
    var localFiles = builder.Configuration["ServiceProviders:Uploads:LocalDirectory"];
    if (builder.Environment.IsDevelopment() && !string.IsNullOrWhiteSpace(localFiles))
    {
        var disk = new Solo_Mate_backend.Services.ServiceProviders.LocalDiskProviderFileStorage(localFiles);
        builder.Services.AddSingleton<Solo_Mate_backend.Interfaces.Services.ServiceProviders.IProviderFileStorage>(disk);
        builder.Services.AddSingleton<Solo_Mate_backend.Services.ServiceProviders.IProviderFileReader>(disk);
    }

    mvc.ConfigureApplicationPartManager(parts =>
    {
        parts.FeatureProviders.Add(
            new DevelopmentProviderControllers());
    });
}

// Profile pictures and place photos (use the provider file storage when it is configured;
// without it the photo endpoints answer 503).
builder.Services.AddScoped<Solo_Mate_backend.Interfaces.Repositories.IMediaRepository, Solo_Mate_backend.Repositories.MediaRepository>();
builder.Services.AddScoped<Solo_Mate_backend.Interfaces.Services.IMediaService, Solo_Mate_backend.Services.Media.MediaService>();
builder.Services.AddScoped<Solo_Mate_backend.Services.ServiceProviders.ListingLocationRepository>();
builder.Services.AddScoped<Solo_Mate_backend.Interfaces.Services.IListingLocationService, Solo_Mate_backend.Services.ServiceProviders.ListingLocationService>();
builder.Services.AddScoped<Solo_Mate_backend.Services.ServiceProviders.ProviderNotificationRepository>();
builder.Services.AddScoped<Solo_Mate_backend.Services.ServiceProviders.ProviderNotificationService>();

// P-5: HelpMe. Development + centralized JWT only; requires approved categories/urgencies.
if (builder.Configuration.GetValue<bool>("HelpMe:Enabled"))
{
    if (!builder.Environment.IsDevelopment() || !jwtEnabled)
    {
        throw new InvalidOperationException(
            "HelpMe requires Development and centralized JWT.");
    }

    Solo_Mate_backend.Services.HelpMe.Application.HelpMeServiceRegistration
        .AddHelpMeModule(builder.Services, builder.Configuration, builder.Environment);
    mvc.ConfigureApplicationPartManager(parts =>
        parts.FeatureProviders.Add(
            new Solo_Mate_backend.Controllers.HelpMe.HelpMeControllerFeatureProvider(true)));
}

// P-6: Notifications inbox, preferences and devices (worker only with approved cadence).
if (builder.Configuration.GetValue<bool>("Notifications:ApiEnabled"))
{
    if (!builder.Environment.IsDevelopment() || !jwtEnabled)
    {
        throw new InvalidOperationException(
            "Notifications require Development and centralized JWT.");
    }

    Solo_Mate_backend.Services.Notifications.Application.NotificationServiceRegistration
        .AddNotificationsModule(builder.Services, builder.Configuration, builder.Environment);
    mvc.ConfigureApplicationPartManager(parts =>
        parts.FeatureProviders.Add(
            new Solo_Mate_backend.Controllers.Notifications.NotificationsControllerFeatureProvider(true)));
}

// Swagger
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    // Nested response types (NearMeService.State, TripMatchService.State) share a short name;
    // prefix them with their declaring type. Every other schema id stays the default one.
    var defaultSchemaId = new Swashbuckle.AspNetCore.SwaggerGen.SchemaGeneratorOptions().SchemaIdSelector;
    options.CustomSchemaIds(type => type.IsNested && !type.IsGenericType && type.DeclaringType is not null
        ? type.DeclaringType.Name + type.Name
        : defaultSchemaId(type));
    // PUT me/profile/photo has a multipart action and a JSON action (chosen by Content-Type);
    // OpenAPI allows one operation per method and path, so document the first.
    options.ResolveConflictingActions(descriptions => descriptions.First());

    if (connectMeEnabled)
    {
        options.AddSecurityDefinition(
            "ConnectMeBearer",
            new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                Description =
                    "Existing centralized JWT access token."
            });

        options.OperationFilter<
            ConnectMeSwaggerOperationFilter>();
    }
});

// P-11: document the centralized JWT bearer scheme on every [Authorize] operation.
builder.Services.AddSoloMateSwaggerSecurity();

// Authorization
builder.Services.AddAuthorization();

// Isolated Home, Profile & Settings demonstration.
// Explicit opt-in; production activation is prohibited.
var profileDemoEnabled = builder.Configuration
    .GetValue<bool>("HomeProfileSettingsDemo:Enabled");

if (profileDemoEnabled)
{
    if (!builder.Environment.IsDevelopment() || !jwtEnabled)
        throw new InvalidOperationException(
            "Profile demo requires Development and centralized JWT.");

    var demoConnection =
        new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(
            builder.Configuration.GetConnectionString("SoloMate")
            ?? throw new InvalidOperationException(
                "Demo database connection is missing."));

    if (!Solo_Mate_backend.Configurations.HostedDatabase.IsApprovedTarget(demoConnection) ||
        !string.Equals(
            demoConnection.InitialCatalog,
            localRuntimeDatabase ?? "SoloMateDb_ProfileIntegration_e31526b_Recovery",
            StringComparison.OrdinalIgnoreCase) ||
        !string.IsNullOrEmpty(demoConnection.AttachDBFilename))
    {
        throw new InvalidOperationException(
            "Profile demo requires the approved isolated database.");
    }

    Solo_Mate_backend.Controllers
        .HomeProfileSettingsDemoFeatureProvider
        .EnsureNoRegistrationConflicts(builder.Services);

    builder.Services.AddHomeProfileSettings();

    // Use the Trip Planning-backed Home source only when both
    // isolated modules are explicitly enabled. Otherwise preserve
    // UnavailableHomeUpcomingTripsSource as the default fallback.
    if (tripPlanningEnabled)
    {
        builder.Services.Replace(
            ServiceDescriptor.Scoped<
                IHomeUpcomingTripsSource,
                HomeUpcomingTripsSourceAdapter>());
    }

    mvc.ConfigureApplicationPartManager(manager =>
        manager.FeatureProviders.Add(
            new Solo_Mate_backend.Controllers
                .HomeProfileSettingsDemoFeatureProvider()));
}

var app = builder.Build();

// Verify the database before opening the HTTP listener. Never apply migrations here.
if (tripPlanningEnabled)
{
    // A serverless Azure SQL database that auto-paused answers "not currently
    // available" while it resumes; wait for it instead of failing startup.
    // Identity and migration mismatches still fail immediately.
    var resumeDeadline = DateTime.UtcNow.AddSeconds(90);
    while (true)
    {
        try
        {
            await TripPlanningRuntimeGuard.VerifyDatabaseAsync(app.Services, app.Configuration);
            break;
        }
        catch (Exception ex) when (DateTime.UtcNow < resumeDeadline &&
            (ex as Microsoft.Data.SqlClient.SqlException ?? ex.InnerException as Microsoft.Data.SqlClient.SqlException)
                is { Number: 40613 or 40197 or 40501 or 49918 or 49919 or 49920 or 4060 or -2 })
        {
            await Task.Delay(TimeSpan.FromSeconds(5));
        }
    }
}

if (connectMeEnabled)
{
    await using var connectMeScope =
        app.Services.CreateAsyncScope();

    await ConnectMeRuntimeDatabaseGuard.VerifyAsync(
        connectMeScope.ServiceProvider
            .GetRequiredService<AppDbContext>(),
        app.Lifetime.ApplicationStopping,
        localRuntimeDatabase);

    _ = connectMeScope.ServiceProvider.GetRequiredService<
        Solo_Mate_backend.Interfaces.Services.ConnectMe.IConnectMeService>();

    _ = connectMeScope.ServiceProvider.GetRequiredService<
        Solo_Mate_backend.Interfaces.Services.ConnectMe.IMessageService>();
}

if (administrationEnabled)
{
    await using var scope = app.Services.CreateAsyncScope();
    var guard = scope.ServiceProvider.GetRequiredService<AdministrationDatabaseGuard>();
    await guard.VerifyAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>(), app.Lifetime.ApplicationStopping);
}

if (serviceProvidersEnabled)
{
    await using var providerScope =
        app.Services.CreateAsyncScope();

    var guard = providerScope.ServiceProvider
        .GetRequiredService<ProviderDatabaseGuard>();

    await guard.VerifyAsync(
        providerScope.ServiceProvider
            .GetRequiredService<AppDbContext>(),
        app.Lifetime.ApplicationStopping);
}

// Global exception handling
app.UseMiddleware<ExceptionMiddleware>();

// Swagger configuration
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}

// Middleware pipeline
app.UseCors("SoloMateCors");

if (jwtEnabled)
{
    app.UseAuthentication();
}

app.UseAuthorization();

// Existing endpoints
app.MapControllers();
if (connectMeEnabled &&
    jwtEnabled &&
    app.Environment.IsDevelopment() &&
    app.Configuration.GetValue<bool>("ConnectMe:SignalR:Enabled"))
{
    app.MapHub<ChatHub>("/hubs/chat");
}

app.Run();
