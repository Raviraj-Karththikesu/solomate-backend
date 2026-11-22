namespace Solo_Mate_backend.DTOs.ServiceProviders;

public sealed class ProviderAccountResponse
{
    public Guid UserId { get; init; }

    public string FullName { get; init; } = string.Empty;

    public string Email { get; init; } = string.Empty;

    public string? PhoneNumber { get; init; }

    public bool IsEmailVerified { get; init; }
}
