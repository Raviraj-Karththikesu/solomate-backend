
namespace Solo_Mate_backend.DTOs.Administration;

public sealed class UserAdminDto
{
    public Guid UserId { get; init; }

    public string FullName { get; init; }
        = string.Empty;

    public string Email { get; init; }
        = string.Empty;

    public string Role { get; init; }
        = string.Empty;

    public bool IsActive { get; init; }

    public bool IsEmailVerified { get; init; }

    public DateTime CreatedAt { get; init; }

    public DateTime? UpdatedAt { get; init; }

    public byte[] Version { get; init; }
        = Array.Empty<byte>();
}
