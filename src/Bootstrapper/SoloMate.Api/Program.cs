using SoloMate.Api.Extensions;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSoloMateFoundation(builder.Configuration);
builder.Services.AddSoloMateModules(builder.Configuration);

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseSoloMateFoundation();
app.MapControllers();

app.Run();

public partial class Program;

