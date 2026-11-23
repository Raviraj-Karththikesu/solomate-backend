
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

var builder = WebApplication.CreateBuilder(args);

// Controllers and SignalR
var mvc = builder.Services.AddControllers();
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

// Swagger
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// Authorization
builder.Services.AddAuthorization();

var app = builder.Build();

if (administrationEnabled)
{
    await using var scope = app.Services.CreateAsyncScope();
    var guard = scope.ServiceProvider.GetRequiredService<AdministrationDatabaseGuard>();
    await guard.VerifyAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>(), app.Lifetime.ApplicationStopping);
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
