namespace Solo_Mate_backend.DTOs.Settings;

public sealed class UserPreferenceResponse
{
    public string PreferredLanguageCode { get; init; }
        = string.Empty;

    public string Theme { get; init; } = string.Empty;

    public bool LocationPreferenceEnabled { get; init; }

    public DateTime? UpdatedAtUtc { get; init; }
}
