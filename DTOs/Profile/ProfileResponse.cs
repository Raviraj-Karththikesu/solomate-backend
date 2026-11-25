namespace Solo_Mate_backend.DTOs.Profile;

public sealed class ProfileResponse
{
    public Guid UserId { get; init; }

    public string FullName { get; init; } = string.Empty;

    public string Email { get; init; } = string.Empty;

    public string? PhoneNumber { get; init; }

    public required string DisplayName { get; init; }

    public required string CountryCode { get; init; }

    public string? City { get; init; }

    public string? Bio { get; init; }

    public string? PhotoUrl { get; init; }

    public bool IsEmailVerified { get; init; }

    public DateTime CreatedAt { get; init; }

    public DateTimeOffset CreatedAtUtc { get; init; }

    public DateTimeOffset UpdatedAtUtc { get; init; }

    public required string RowVersion { get; init; }
}
