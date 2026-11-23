using Solo_Mate_backend.Configurations;
using Solo_Mate_backend.Hubs;
using Solo_Mate_backend.Interfaces.Repositories;
using Solo_Mate_backend.Interfaces.Services;
using Solo_Mate_backend.Middleware;
using Solo_Mate_backend.Repositories;
using Solo_Mate_backend.Services;
using Solo_Mate_backend.Services.Authentication;
using Solo_Mate_backend.Services.TripPlanning;

var builder = WebApplication.CreateBuilder(args);

// Controllers and SignalR
var tripPlanningEnabled = builder.Configuration.GetValue<bool>("TripPlanning:Enabled");

builder.Services.AddControllers()
    .ConfigureApplicationPartManager(manager =>
        manager.FeatureProviders.Add(
            new TripPlanningControllerFeatureProvider(tripPlanningEnabled)));
builder.Services.AddSignalR();

// CORS
builder.Services.AddCors(options =>
{
    options.AddPolicy("SoloMateCors", policy =>
    {
        policy
            .WithOrigins("http://localhost:4200")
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

if (jwtEnabled)
{
    if (!builder.Environment.IsDevelopment())
    {
        throw new InvalidOperationException(
            "JWT runtime activation is currently approved only for development.");
    }

    builder.Services.AddJwtSecurityFoundation(
        builder.Configuration);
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
}

// Swagger
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// Authorization
builder.Services.AddAuthorization();

var app = builder.Build();

// Verify the database before opening the HTTP listener. Never apply migrations here.
if (tripPlanningEnabled)
{
    await TripPlanningRuntimeGuard.VerifyDatabaseAsync(app.Services, app.Configuration);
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
app.MapHub<ChatHub>("/hubs/chat");

app.Run();
