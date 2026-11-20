using Solo_Mate_backend.Enums;

namespace Solo_Mate_backend.Models;

public class User
{
    public Guid UserId { get; set; } = Guid.NewGuid();

    public string FullName { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public string NormalizedEmail { get; private set; } = string.Empty;

    public string? PhoneNumber { get; set; }

    public string? PasswordHash { get; set; }

    public UserRole Role { get; set; } = UserRole.Traveler;

    public bool IsEmailVerified { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAt { get; set; }

    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}
