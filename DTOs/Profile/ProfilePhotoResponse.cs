namespace Solo_Mate_backend.DTOs.Profile;

public sealed class ProfilePhotoResponse
{
    public string? PhotoUrl { get; init; }

    public string RowVersion { get; init; } = string.Empty;
}
