using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Controllers.Administration;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.DTOs.Administration;
using Solo_Mate_backend.Interfaces.Services;
using Solo_Mate_backend.Services.Authentication;
using Solo_Mate_backend.Services.ServiceProviders;

namespace Solo_Mate_backend.Controllers;

[NonController, ApiController, AdminError]
[Route("api/v1/admin/provider-profiles")]
[Authorize(Roles = AuthConstants.Roles.SystemAdministrator)]
public sealed class AdminProvidersController(IAdminProviderService service) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<AdminProviderDto>> List([FromQuery] AdminProviderQuery query, CancellationToken ct) =>
        service.ListAsync(User, query, ct);

    [HttpGet("{id:guid}")]
    public Task<AdminProviderDto> Get(Guid id, CancellationToken ct) => service.GetAsync(User, id, ct);

    [HttpPost("{id:guid}/review")]
    public Task<AdminProviderDto> Review(Guid id, [FromBody] AdminProviderReviewRequest request, CancellationToken ct) =>
        service.ReviewAsync(User, id, request, ct);

    /// <summary>Verification documents the provider uploaded (private; administrators only).</summary>
    [HttpPost("{id:guid}/status")]
    public Task<AdminProviderDto> SetStatus(Guid id, [FromBody] AdminProviderStatusRequest request, CancellationToken ct) =>
        service.SetStatusAsync(User, id, request, ct);

    [HttpGet("{id:guid}/documents")]
    public async Task<IReadOnlyList<AdminProviderDocumentDto>> Documents(
        Guid id, [FromServices] AppDbContext db, CancellationToken ct) =>
        await db.ProviderDocuments.AsNoTracking()
            .Where(d => d.ProviderId == id)
            .OrderBy(d => d.DocumentType)
            .Select(d => new AdminProviderDocumentDto(d.DocumentId, d.DocumentType, d.ExpiresAt))
            .ToListAsync(ct);

    /// <summary>Opens one verification document for review.</summary>
    [HttpGet("{id:guid}/documents/{documentId:guid}")]
    public async Task<IActionResult> Document(
        Guid id, Guid documentId, [FromServices] AppDbContext db, [FromServices] IServiceProvider services,
        CancellationToken ct)
    {
        var key = await db.ProviderDocuments.AsNoTracking()
            .Where(d => d.ProviderId == id && d.DocumentId == documentId)
            .Select(d => d.StorageKey)
            .FirstOrDefaultAsync(ct);
        if (key is null) return NotFound();

        if (services.GetService(typeof(IProviderFileReader)) is not IProviderFileReader reader)
        {
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Document storage is unavailable.");
        }

        var stream = await reader.OpenReadAsync(key, ct);
        if (stream is null) return NotFound();

        var buffer = new MemoryStream();
        await using (stream) await stream.CopyToAsync(buffer, ct);
        var bytes = buffer.ToArray();
        var isPdf = bytes.Length >= 4 && bytes[0] == 0x25 && bytes[1] == 0x50 && bytes[2] == 0x44 && bytes[3] == 0x46;
        var isPng = bytes.Length >= 4 && bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47;
        var isJpeg = bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF;
        var type = isPdf ? "application/pdf" : isPng ? "image/png" : isJpeg ? "image/jpeg" : "application/octet-stream";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers.CacheControl = "no-store";
        return File(bytes, type);
    }
}

public sealed record AdminProviderDocumentDto(Guid DocumentId, string DocumentType, DateTimeOffset? ExpiresAt);
