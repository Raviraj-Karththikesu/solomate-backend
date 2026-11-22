using Solo_Mate_backend.Data;
using Solo_Mate_backend.Models;
using Solo_Mate_backend.Interfaces.Repositories.Authentication;

namespace Solo_Mate_backend.Repositories.Authentication;

public sealed class AuthAuditEventRepository
    : IAuthAuditEventRepository
{
    private readonly AppDbContext _context;

    public AuthAuditEventRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task AddAsync(
        AuthAuditEvent auditEvent,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(auditEvent);

        await _context.AuthAuditEvents.AddAsync(
            auditEvent,
            cancellationToken);
    }
}
