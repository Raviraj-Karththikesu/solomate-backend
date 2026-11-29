using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.Services.Health;

namespace Solo_Mate_backend.Controllers;

// Approved infrastructure-check exception: this controller may use AppDbContext directly.
// It only reads connectivity and migration history; it never applies migrations.
[ApiController]
[Route("api/health")]
public class HealthController : ControllerBase
{
    private static readonly TimeSpan CheckTimeout = TimeSpan.FromSeconds(5);
    private readonly AppDbContext _context;
    private readonly IServiceProvider _services;
    private readonly IHostEnvironment _environment;

    public HealthController(AppDbContext context, IServiceProvider services, IHostEnvironment environment)
    {
        _context = context;
        _services = services;
        _environment = environment;
    }

    // Original contract preserved unchanged (HTTP 200 / 503 and response shape).
    [HttpGet]
    public async Task<IActionResult> GetHealth(CancellationToken cancellationToken)
    {
        bool databaseConnected;

        try
        {
            databaseConnected = await _context.Database.CanConnectAsync(cancellationToken);
        }
        catch (Exception)
        {
            databaseConnected = false;
        }

        return StatusCode(
            databaseConnected ? 200 : 503,
            new
            {
                Application = "SoloMate Backend",
                Status = databaseConnected
                    ? "Healthy"
                    : "Unhealthy",
                Database = databaseConnected
                    ? "Connected"
                    : "Disconnected",
                Timestamp = DateTime.UtcNow
            });
    }

    /// <summary>Liveness: the process is running and serving requests. No dependency is touched.</summary>
    [HttpGet("live")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public IActionResult GetLiveness()
    {
        Response.Headers.CacheControl = "no-store";
        return Ok(new { Status = "Alive", Timestamp = DateTime.UtcNow });
    }

    /// <summary>
    /// Readiness: the database is reachable and its applied migrations match the application
    /// model. Pending migrations make the instance not ready (schema mismatch) and are only
    /// reported. Optional integrations are listed in Development and never fail readiness.
    /// </summary>
    [HttpGet("ready")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GetReadiness(CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(CheckTimeout);

        string database;
        string schema;
        try
        {
            database = await _context.Database.CanConnectAsync(timeout.Token) ? "Connected" : "Unavailable";
            if (database == "Connected")
            {
                var pending = (await _context.Database.GetPendingMigrationsAsync(timeout.Token)).Count();
                schema = pending == 0 ? "Current" : "MigrationsPending";
            }
            else
            {
                schema = "Unknown";
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            database = "Timeout";
            schema = "Unknown";
        }
        catch (Exception)
        {
            // No exception text: it can contain server names or connection details.
            database = "Unavailable";
            schema = "Unknown";
        }

        var ready = database == "Connected" && schema == "Current";
        Response.Headers.CacheControl = "no-store";
        object body = _environment.IsDevelopment()
            ? new
            {
                Status = ready ? "Ready" : "NotReady",
                Checks = new { Database = database, Schema = schema },
                OptionalDependencies = new DependencyStatusService(_services).GetOptionalDependencies(),
                Timestamp = DateTime.UtcNow
            }
            : new
            {
                Status = ready ? "Ready" : "NotReady",
                Checks = new { Database = database, Schema = schema },
                Timestamp = DateTime.UtcNow
            };
        return StatusCode(ready ? 200 : 503, body);
    }
}
