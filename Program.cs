
using Solo_Mate_backend.Configurations;
using Solo_Mate_backend.Hubs;
using Solo_Mate_backend.Interfaces.Repositories;
using Solo_Mate_backend.Interfaces.Services;
using Solo_Mate_backend.Middleware;
using Solo_Mate_backend.Repositories;
using Solo_Mate_backend.Services;
using Solo_Mate_backend.Services.Authentication;

var builder = WebApplication.CreateBuilder(args);

// Controllers and SignalR
builder.Services.AddControllers();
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

// Swagger
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// Authorization
builder.Services.AddAuthorization();

var app = builder.Build();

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
