using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.Repositories.ConnectMe;
using Solo_Mate_backend.Services.Authentication;
using Solo_Mate_backend.Interfaces.Repositories;
using Solo_Mate_backend.Interfaces.Services;
using Solo_Mate_backend.Interfaces.Services.ServiceProviders;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Services.ServiceProviders;

namespace Solo_Mate_backend.Services.Media;

/// <summary>
/// Stores photos in the private file storage (the same one provider listing images
/// use). Storage keys are generated here and never sent to clients.
/// </summary>
public sealed class MediaService(IMediaRepository repository, IServiceProvider services) : IMediaService
{
    private IProviderFileStorage Storage =>
        services.GetService<IProviderFileStorage>() is { IsConfigured: true } storage
            ? storage
            : throw new MediaException(MediaError.StorageUnavailable, "Photo storage is not configured.");

    private IProviderFileReader Reader =>
        services.GetService<IProviderFileReader>()
        ?? throw new MediaException(MediaError.StorageUnavailable, "Photo storage is not configured.");

    public static string ProfilePhotoUrl(Guid userId, string photoKey) =>
        // The last key segment changes with every upload, so clients reload a new picture.
        $"/api/v1/users/{userId:D}/photo?v={photoKey[(photoKey.LastIndexOf('/') + 1)..]}";

    public static string PlacePhotoUrl(Guid attractionId, Guid mediaId) =>
        $"/api/v1/attractions/{attractionId:D}/photos/{mediaId:D}";

    public async Task<string> SetProfilePhotoAsync(Guid userId, Stream content, CancellationToken cancellationToken)
    {
        var (found, oldKey) = await repository.GetProfilePhotoKeyAsync(userId, cancellationToken);
        if (!found)
            throw new MediaException(MediaError.NotFound, "Create your profile before adding a photo.");

        var (bytes, type) = await ImageFileRules.ReadAsync(content, cancellationToken);
        var key = $"profiles/{userId:N}/photo/{Guid.NewGuid():N}";

        using (var stream = new MemoryStream(bytes))
            await Storage.PutAsync(key, stream, type, cancellationToken);

        if (!await repository.SetProfilePhotoKeyAsync(userId, key, cancellationToken))
        {
            await Storage.DeleteAsync(key, cancellationToken);
            throw new MediaException(MediaError.NotFound, "Create your profile before adding a photo.");
        }

        if (oldKey is not null) await TryDeleteAsync(oldKey, cancellationToken);

        return ProfilePhotoUrl(userId, key);
    }

    public async Task RemoveProfilePhotoAsync(Guid userId, CancellationToken cancellationToken)
    {
        var (found, key) = await repository.GetProfilePhotoKeyAsync(userId, cancellationToken);
        if (!found || key is null) return;

        await repository.SetProfilePhotoKeyAsync(userId, null, cancellationToken);
        await TryDeleteAsync(key, cancellationToken);
    }

    public async Task<MediaFile?> OpenProfilePhotoAsync(Guid userId, CancellationToken cancellationToken)
    {
        var (found, key) = await repository.GetProfilePhotoKeyAsync(userId, cancellationToken);
        if (!found || key is null) return null;
        if (key.StartsWith("profile-photo-v1/", StringComparison.Ordinal))
            return await OpenLegacyProfilePhotoAsync(userId, key, cancellationToken);

        // Do not pass unknown or other users' keys to private file storage.
        var prefix = $"profiles/{userId:N}/photo/";
        if (!key.StartsWith(prefix, StringComparison.Ordinal) ||
            key.Length != prefix.Length + 32 ||
            !Guid.TryParseExact(key[prefix.Length..], "N", out _)) return null;
        return await OpenAsync(key, cancellationToken);
    }

    private async Task<MediaFile?> OpenLegacyProfilePhotoAsync(
        Guid userId, string key, CancellationToken cancellationToken)
    {
        const string prefix = "profile-photo-v1/";
        const int maxBytes = 512 * 1024;
        if (key.Length != prefix.Length + 32 ||
            !Guid.TryParseExact(key[prefix.Length..], "N", out var photoId)) return null;

        // Preserve the original Development-only location and traveler privacy rules.
        var host = services.GetService<IWebHostEnvironment>();
        var configuredRoot = services.GetService<IConfiguration>()?["ProfilePhotos:LocalDirectory"];
        if (host is null || !host.IsDevelopment() || string.IsNullOrWhiteSpace(configuredRoot) ||
            !Path.IsPathFullyQualified(configuredRoot)) return null;
        var root = Path.GetFullPath(configuredRoot);
        var contentRoot = Path.GetFullPath(host.ContentRootPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var comparableRoot = root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (comparableRoot.Equals(contentRoot, StringComparison.OrdinalIgnoreCase) ||
            comparableRoot.StartsWith(contentRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) return null;

        var principal = services.GetService<IHttpContextAccessor>()?.HttpContext?.User;
        var subjects = principal?.FindAll(AuthConstants.JwtClaims.Subject).ToArray();
        if (principal?.Identity?.IsAuthenticated != true || subjects is null || subjects.Length != 1 ||
            !Guid.TryParseExact(subjects[0].Value, "D", out var actor) || actor == Guid.Empty) return null;
        var db = services.GetService<AppDbContext>();
        if (db is null) return null;
        var discovery = new ConnectMeDiscoveryProjectionRepository(db);
        try
        {
            await discovery.EnsureEligibleActorAsync(actor, cancellationToken);
            if (actor != userId && await discovery.GetAuthorizedProfileAsync(actor, userId, cancellationToken) is null)
                return null;
            var path = Path.Combine(root, photoId.ToString("N") + ".jpg");
            if (!File.Exists(path)) return null;
            // Bound memory use even if an external local process changes the file.
            await using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (file.Length <= 0 || file.Length > maxBytes) return null;
            var bytes = new byte[(int)file.Length];
            await file.ReadExactlyAsync(bytes, cancellationToken);
            if (ImageFileRules.Detect(bytes) != "image/jpeg") return null;
            if (actor != userId && await discovery.GetAuthorizedProfileAsync(actor, userId, cancellationToken) is null)
                return null;
            return new MediaFile(new MemoryStream(bytes, writable: false), "image/jpeg");
        }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
    }

    public async Task<IReadOnlyList<PlacePhotoDto>> ListPlacePhotosAsync(Guid attractionId, CancellationToken cancellationToken)
    {
        if (!await repository.AttractionExistsAsync(attractionId, activeOnly: false, cancellationToken))
            throw new MediaException(MediaError.NotFound, "Place not found.");

        var rows = await repository.ListAttractionMediaAsync(attractionId, cancellationToken);
        return rows.Select(m => new PlacePhotoDto(m.MediaId, PlacePhotoUrl(attractionId, m.MediaId), m.SortOrder)).ToArray();
    }

    public async Task<PlacePhotoDto> AddPlacePhotoAsync(Guid attractionId, Stream content, CancellationToken cancellationToken)
    {
        if (!await repository.AttractionExistsAsync(attractionId, activeOnly: false, cancellationToken))
            throw new MediaException(MediaError.NotFound, "Place not found.");

        var existing = await repository.ListAttractionMediaAsync(attractionId, cancellationToken);
        if (existing.Count >= ImageFileRules.MaxPhotosPerPlace)
            throw new MediaException(MediaError.Limit, $"A place can have up to {ImageFileRules.MaxPhotosPerPlace} photos.");

        var (bytes, type) = await ImageFileRules.ReadAsync(content, cancellationToken);
        var media = new AttractionMedia
        {
            AttractionId = attractionId,
            MediaType = type,
            StorageKey = $"places/{attractionId:N}/photos/{Guid.NewGuid():N}"
        };

        using (var stream = new MemoryStream(bytes))
            await Storage.PutAsync(media.StorageKey, stream, type, cancellationToken);

        try
        {
            await repository.AddAttractionMediaAsync(media, cancellationToken);
        }
        catch
        {
            await TryDeleteAsync(media.StorageKey, cancellationToken);
            throw;
        }

        return new PlacePhotoDto(media.MediaId, PlacePhotoUrl(attractionId, media.MediaId), media.SortOrder);
    }

    public async Task RemovePlacePhotoAsync(Guid attractionId, Guid mediaId, CancellationToken cancellationToken)
    {
        var media = await repository.GetAttractionMediaAsync(attractionId, mediaId, cancellationToken)
            ?? throw new MediaException(MediaError.NotFound, "Photo not found.");

        await repository.RemoveAttractionMediaAsync(media, cancellationToken);
        await TryDeleteAsync(media.StorageKey, cancellationToken);
    }

    public async Task<MediaFile?> OpenPlacePhotoAsync(Guid attractionId, Guid mediaId, CancellationToken cancellationToken)
    {
        if (!await repository.AttractionExistsAsync(attractionId, activeOnly: true, cancellationToken)) return null;

        var media = await repository.GetAttractionMediaAsync(attractionId, mediaId, cancellationToken);
        return media is null ? null : await OpenAsync(media.StorageKey, cancellationToken, media.MediaType);
    }

    private async Task<MediaFile?> OpenAsync(string key, CancellationToken cancellationToken, string? knownType = null)
    {
        var stream = await Reader.OpenReadAsync(key, cancellationToken);
        if (stream is null) return null;

        if (knownType is not null) return new MediaFile(stream, knownType);

        // Profile pictures keep no type column: read it back from the file header.
        var head = new byte[12];
        var read = await stream.ReadAsync(head, cancellationToken);
        stream.Position = 0;
        var type = ImageFileRules.Detect(head.AsSpan(0, read));
        if (type is null)
        {
            await stream.DisposeAsync();
            return null;
        }

        return new MediaFile(stream, type);
    }

    private async Task TryDeleteAsync(string key, CancellationToken cancellationToken)
    {
        try { await Storage.DeleteAsync(key, cancellationToken); }
        catch (Exception) { /* An orphaned private file is harmless; the row is already gone. */ }
    }
}
