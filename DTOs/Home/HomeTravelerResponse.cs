namespace Solo_Mate_backend.DTOs.Home;

public sealed class HomeTravelerResponse
{
    public Guid UserId { get; init; }

    public string FullName { get; init; } = string.Empty;

    public string? PhotoUrl { get; init; }
}
