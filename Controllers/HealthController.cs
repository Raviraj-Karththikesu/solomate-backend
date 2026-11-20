using Microsoft.AspNetCore.Mvc;
using Solo_Mate_backend.Data;

namespace Solo_Mate_backend.Controllers;

[ApiController]
[Route("api/health")]
public class HealthController : ControllerBase
{
    private readonly AppDbContext _context;

    public HealthController(AppDbContext context)
    {
        _context = context;
    }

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
}
