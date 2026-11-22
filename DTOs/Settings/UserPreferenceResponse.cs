namespace Solo_Mate_backend.DTOs.Settings;

public sealed class UserPreferenceResponse
{
    public required string PreferredLanguageCode { get; init; }

    public required string Theme { get; init; }

    public DateTimeOffset UpdatedAtUtc { get; init; }
}
