namespace Solo_Mate_backend.Interfaces.Services;

public sealed record MediaFile(Stream Content, string MediaType);

public sealed record PlacePhotoDto(Guid MediaId, string Url, int SortOrder);

/// <summary>Profile pictures and place photos (upload, list, remove, read).</summary>
public interface IMediaService
{
    /// <summary>Saves a new profile picture and returns its URL.</summary>
    Task<string> SetProfilePhotoAsync(Guid userId, Stream content, CancellationToken cancellationToken);

    Task RemoveProfilePhotoAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>The user's profile picture, or null when there is none.</summary>
    Task<MediaFile?> OpenProfilePhotoAsync(Guid userId, CancellationToken cancellationToken);

    Task<IReadOnlyList<PlacePhotoDto>> ListPlacePhotosAsync(Guid attractionId, CancellationToken cancellationToken);

    Task<PlacePhotoDto> AddPlacePhotoAsync(Guid attractionId, Stream content, CancellationToken cancellationToken);

    Task RemovePlacePhotoAsync(Guid attractionId, Guid mediaId, CancellationToken cancellationToken);

    /// <summary>A photo of an active place, or null.</summary>
    Task<MediaFile?> OpenPlacePhotoAsync(Guid attractionId, Guid mediaId, CancellationToken cancellationToken);
}
