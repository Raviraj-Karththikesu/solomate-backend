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
        return !found || key is null ? null : await OpenAsync(key, cancellationToken);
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
