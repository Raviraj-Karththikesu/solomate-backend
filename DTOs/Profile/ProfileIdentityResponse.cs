namespace Solo_Mate_backend.DTOs.Profile;

public sealed class ProfileIdentityResponse
{
    public Guid UserId { get; init; }

    public string FullName { get; init; } = string.Empty;

    public string Email { get; init; } = string.Empty;

    public string? PhoneNumber { get; init; }

    public bool IsEmailVerified { get; init; }

    public DateTime CreatedAt { get; init; }
}
