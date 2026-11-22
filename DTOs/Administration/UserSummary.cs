
namespace Solo_Mate_backend.DTOs.Administration;

public sealed class UserSummary
{
    public Guid UserId { get; init; }

    public string FullName { get; init; }
        = string.Empty;

    public string Role { get; init; }
        = string.Empty;

    public bool IsActive { get; init; }

    public DateTime CreatedAt { get; init; }
}
