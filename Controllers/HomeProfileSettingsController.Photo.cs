using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SkiaSharp;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.Repositories.ConnectMe;
using Solo_Mate_backend.Services.Authentication;

namespace Solo_Mate_backend.Controllers;

// Development-only storage. All reads are authenticated, never public static files.
public sealed partial class HomeProfileSettingsController
{
    private const int PhotoLimit = 512 * 1024;
    private const string PhotoPrefix = "profile-photo-v1/";
    public sealed record PhotoUpload(string Base64);

    private Guid? PhotoActor()
    {
        var subjects = User.FindAll(AuthConstants.JwtClaims.Subject).ToArray();
        return subjects.Length == 1 && Guid.TryParseExact(subjects[0].Value, "D", out var id)
            && id != Guid.Empty ? id : null;
    }

    private static string? PhotoRoot(IWebHostEnvironment host, IConfiguration config)
    {
        var root = config["ProfilePhotos:LocalDirectory"];
        if (!host.IsDevelopment() || string.IsNullOrWhiteSpace(root) || !Path.IsPathFullyQualified(root))
            return null;
        var full = Path.GetFullPath(root);
        var content = Path.GetFullPath(host.ContentRootPath).TrimEnd(Path.DirectorySeparatorChar);
        if (full.Equals(content, StringComparison.OrdinalIgnoreCase) ||
            full.StartsWith(content + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            return null;
        return full;
    }

    private static string? PhotoPath(string root, string? key)
    {
        if (key is null || !key.StartsWith(PhotoPrefix, StringComparison.Ordinal) ||
            !Guid.TryParseExact(key[PhotoPrefix.Length..], "N", out var id)) return null;
        return Path.Combine(root, id.ToString("N") + ".jpg");
    }

    private static void RemoveStoredPhoto(string root, string? key)
    {
        var path = PhotoPath(root, key);
        if (path is null) return;
        try { System.IO.File.Delete(path); }
        catch (IOException) { /* orphan cleanup is a local maintenance task */ }
        catch (UnauthorizedAccessException) { }
    }

    private static async Task<bool> PhotoEligible(AppDbContext db, Guid actor, CancellationToken ct)
    {
        try
        {
            await new ConnectMeDiscoveryProjectionRepository(db).EnsureEligibleActorAsync(actor, ct);
            return true;
        }
        catch (UnauthorizedAccessException) { return false; }
    }

    [HttpGet("profile/photo")]
    public Task<IActionResult> GetOwnPhoto([FromServices] AppDbContext db,
        [FromServices] IWebHostEnvironment host, [FromServices] IConfiguration config,
        CancellationToken ct) => ReadPhoto(null, db, host, config, ct);

    [HttpGet("profile/photo/{travelerId:guid}")]
    public Task<IActionResult> GetTravelerPhoto(Guid travelerId, [FromServices] AppDbContext db,
        [FromServices] IWebHostEnvironment host, [FromServices] IConfiguration config,
        CancellationToken ct) => ReadPhoto(travelerId, db, host, config, ct);

    private async Task<IActionResult> ReadPhoto(Guid? travelerId, AppDbContext db,
        IWebHostEnvironment host, IConfiguration config, CancellationToken ct)
    {
        Response.Headers.CacheControl = "private, no-store";
        var root = PhotoRoot(host, config);
        if (root is null) return StatusCode(503);
        var actor = PhotoActor();
        if (actor is null) return Unauthorized();
        if (!await PhotoEligible(db, actor.Value, ct)) return Forbid();
        var target = travelerId ?? actor.Value;
        if (target == Guid.Empty) return NotFound();
        if (target != actor.Value && await new ConnectMeDiscoveryProjectionRepository(db)
            .GetAuthorizedProfileAsync(actor.Value, target, ct) is null) return NotFound();
        var key = await db.Profiles.AsNoTracking().Where(p => p.UserId == target)
            .Select(p => p.PhotoMediaKey).SingleOrDefaultAsync(ct);
        var path = PhotoPath(root, key);
        if (path is null)
        {
            if (key is null || !key.StartsWith($"profiles/{target:N}/photo/", StringComparison.Ordinal))
                return NoContent();
            try
            {
                var media = HttpContext.RequestServices.GetRequiredService<Solo_Mate_backend.Interfaces.Services.IMediaService>();
                var photo = await media.OpenProfilePhotoAsync(target, ct);
                if (photo is null) return NoContent();
                await using var content = photo.Content;
                if (!content.CanSeek || content.Length <= 0 || content.Length > PhotoLimit) return NoContent();
                var bytes = new byte[(int)content.Length];
                await content.ReadExactlyAsync(bytes, ct);
                if (target != actor.Value && await new ConnectMeDiscoveryProjectionRepository(db)
                    .GetAuthorizedProfileAsync(actor.Value, target, ct) is null) return NotFound();
                return Ok(new { base64 = Convert.ToBase64String(bytes) });
            }
            catch (Solo_Mate_backend.Services.Media.MediaException) { return NoContent(); }
            catch (IOException) { return NoContent(); }
        }
        if (!System.IO.File.Exists(path)) return NoContent();
        try
        {
            var info = new FileInfo(path);
            if (info.Length > PhotoLimit) return NoContent();
            var bytes = await System.IO.File.ReadAllBytesAsync(path, ct);
            if (bytes.Length > PhotoLimit) return NoContent();
            // Re-check privacy before returning private bytes.
            if (target != actor.Value && await new ConnectMeDiscoveryProjectionRepository(db)
                .GetAuthorizedProfileAsync(actor.Value, target, ct) is null) return NotFound();
            return Ok(new { base64 = Convert.ToBase64String(bytes) });
        }
        catch (IOException) { return NoContent(); }
    }

    // JSON base64 upload (profile avatar). Multipart uploads to the same path go to MediaController.
    [HttpPut("profile/photo")]
    [Consumes("application/json")]
    [RequestSizeLimit(750_000)]
    public async Task<IActionResult> UploadPhoto([FromBody] PhotoUpload upload,
        [FromServices] AppDbContext db, [FromServices] IWebHostEnvironment host,
        [FromServices] IConfiguration config, CancellationToken ct)
    {
        var root = PhotoRoot(host, config);
        if (root is null) return StatusCode(503);
        var actor = PhotoActor();
        if (actor is null) return Unauthorized();
        if (!await PhotoEligible(db, actor.Value, ct)) return Forbid();
        var profile = await db.Profiles.SingleOrDefaultAsync(p => p.UserId == actor.Value, ct);
        if (profile is null) return NotFound();
        if (string.IsNullOrEmpty(upload.Base64) || upload.Base64.Length > 700_000)
            return BadRequest(new { code = "PHOTO_PAYLOAD_INVALID" });
        byte[] raw;
        try { raw = Convert.FromBase64String(upload.Base64); }
        catch (FormatException) { return BadRequest(new { code = "PHOTO_BASE64_INVALID" }); }
        if (raw.Length == 0 || raw.Length > PhotoLimit)
            return BadRequest(new { code = "PHOTO_SIZE_INVALID" });
        // Restrict formats and decoded dimensions; re-encode pixels, never keep EXIF or original file.
        using var codec = SKCodec.Create(new MemoryStream(raw));
        if (codec is null || codec.EncodedFormat is not (SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Png or SKEncodedImageFormat.Webp))
            return BadRequest(new { code = "PHOTO_FORMAT_INVALID" });
        if (codec.Info.Width is < 1 or > 1024 || codec.Info.Height is < 1 or > 1024)
            return BadRequest(new { code = "PHOTO_DIMENSIONS_INVALID" });
        // Still-image codecs can report zero frames; reject only multiple frames.
        if (codec.FrameCount > 1)
            return BadRequest(new { code = "PHOTO_ANIMATED_NOT_ALLOWED" });
        using var bitmap = new SKBitmap(new SKImageInfo(codec.Info.Width, codec.Info.Height,
            SKColorType.Rgba8888, SKAlphaType.Premul));
        if (codec.GetPixels(bitmap.Info, bitmap.GetPixels()) != SKCodecResult.Success)
            return BadRequest(new { code = "PHOTO_DECODE_FAILED" });
        using var encoded = new MemoryStream();
        if (!bitmap.Encode(encoded, SKEncodedImageFormat.Jpeg, 80) || encoded.Length > PhotoLimit)
            return BadRequest(new { code = "PHOTO_ENCODE_FAILED" });
        Directory.CreateDirectory(root);
        var key = PhotoPrefix + Guid.NewGuid().ToString("N");
        var previous = profile.PhotoMediaKey;
        if (previous is not null && PhotoPath(root, previous) is null) return Conflict();
        if (!await PhotoEligible(db, actor.Value, ct)) return Forbid();
        await System.IO.File.WriteAllBytesAsync(PhotoPath(root, key)!, encoded.ToArray(), ct);
        profile.PhotoMediaKey = key;
        profile.UpdatedAtUtc = DateTimeOffset.UtcNow;
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { RemoveStoredPhoto(root, key); return Conflict(); }
        RemoveStoredPhoto(root, previous);
        return NoContent();
    }

    [HttpDelete("profile/photo")]
    public async Task<IActionResult> DeletePhoto([FromServices] AppDbContext db,
        [FromServices] IWebHostEnvironment host, [FromServices] IConfiguration config,
        CancellationToken ct)
    {
        var root = PhotoRoot(host, config);
        if (root is null) return StatusCode(503);
        var actor = PhotoActor();
        if (actor is null) return Unauthorized();
        if (!await PhotoEligible(db, actor.Value, ct)) return Forbid();
        var profile = await db.Profiles.SingleOrDefaultAsync(p => p.UserId == actor.Value, ct);
        if (profile is null) return NotFound();
        var previous = profile.PhotoMediaKey;
        if (previous is not null && PhotoPath(root, previous) is null)
        {
            // Photos uploaded through the media service live outside the avatar folder.
            if (!previous.StartsWith($"profiles/{actor.Value:N}/photo/", StringComparison.Ordinal)) return Conflict();
            var media = HttpContext.RequestServices.GetRequiredService<Solo_Mate_backend.Interfaces.Services.IMediaService>();
            await media.RemoveProfilePhotoAsync(actor.Value, ct);
            return NoContent();
        }
        profile.PhotoMediaKey = null;
        profile.UpdatedAtUtc = DateTimeOffset.UtcNow;
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { return Conflict(); }
        RemoveStoredPhoto(root, previous);
        return NoContent();
    }
}
