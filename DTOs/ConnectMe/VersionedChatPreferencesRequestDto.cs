namespace Solo_Mate_backend.DTOs.ConnectMe;

/// <summary>
/// Partial conversation preference update.
///
/// Omitted/null ExpectedVersion requests initialization.
/// An existing row requires its exact canonical Base64
/// eight-byte SQL rowversion.
/// </summary>
public sealed class VersionedChatPreferencesRequestDto
{
    public bool? IsPinned { get; init; }

    public bool? IsMuted { get; init; }

    public bool? IsArchived { get; init; }

    public bool? MarkedUnread { get; init; }

    public string? ExpectedVersion { get; init; }
}
