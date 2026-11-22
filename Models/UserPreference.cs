namespace Solo_Mate_backend.Models;

public class UserPreference
{
    public Guid UserId { get; set; }

    public string ThemeMode { get; set; } = string.Empty;

    public string LanguageCode { get; set; } = string.Empty;

    public bool HelpingModeEnabled { get; set; }

    public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}
