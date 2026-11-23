using Solo_Mate_backend.Models;

namespace Solo_Mate_backend.Interfaces.Repositories;

public interface IAdminAccountAuditRepository : IAdminAuditRepository
{
    void Stage(AdminAuditEvent audit);
    Task<bool> HasSuspensionAsync(AccountRestriction restriction, string correlation, CancellationToken ct);
}
