using Microsoft.EntityFrameworkCore;
using Solo_Mate_backend.Data;
using Solo_Mate_backend.Enums;

namespace Solo_Mate_backend.Repositories;

internal static class AdminEligibility
{
    internal static Task<bool> IsEligibleAsync(this AppDbContext db, Guid id, CancellationToken ct) =>
        db.Users.AnyAsync(u => u.UserId == id && u.Role == UserRole.SystemAdministrator
            && u.IsActive && u.IsEmailVerified, ct);
}
