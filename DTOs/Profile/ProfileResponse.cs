namespace Solo_Mate_backend.DTOs.Profile;

public sealed class ProfileResponse
{
    public Guid UserId { get; init; }

    public string FullName { get; init; } = string.Empty;

    public string Email { get; init; } = string.Empty;

    public string? PhoneNumber { get; init; }

    public string? Bio { get; init; }

    public string? CountryCode { get; init; }

    public string? PhotoUrl { get; init; }

    public IReadOnlyCollection<string> Languages { get; init; }
        = Array.Empty<string>();

    public bool IsEmailVerified { get; init; }

    public DateTime CreatedAt { get; init; }

    public DateTime? UpdatedAtUtc { get; init; }

    public string RowVersion { get; init; } = string.Empty;
}
