using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Interfaces.Repositories.Authentication;

public interface IAuthAuditEventRepository
{
    Task AddAsync(
        AuthAuditEvent auditEvent,
        CancellationToken cancellationToken = default);
}
