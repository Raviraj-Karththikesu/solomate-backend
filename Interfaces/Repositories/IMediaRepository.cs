using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Interfaces.Repositories;

/// <summary>Data access for profile pictures and place photos.</summary>
public interface IMediaRepository
{
    /// <summary>Current photo key of the user's profile; Found is false when there is no profile.</summary>
    Task<(bool Found, string? PhotoKey)> GetProfilePhotoKeyAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Sets (or clears, with null) the profile photo key. Returns false when there is no profile.</summary>
    Task<bool> SetProfilePhotoKeyAsync(Guid userId, string? photoKey, CancellationToken cancellationToken);

    Task<bool> AttractionExistsAsync(Guid attractionId, bool activeOnly, CancellationToken cancellationToken);

    Task<IReadOnlyList<AttractionMedia>> ListAttractionMediaAsync(Guid attractionId, CancellationToken cancellationToken);

    Task<AttractionMedia?> GetAttractionMediaAsync(Guid attractionId, Guid mediaId, CancellationToken cancellationToken);

    Task AddAttractionMediaAsync(AttractionMedia media, CancellationToken cancellationToken);

    Task RemoveAttractionMediaAsync(AttractionMedia media, CancellationToken cancellationToken);
}
