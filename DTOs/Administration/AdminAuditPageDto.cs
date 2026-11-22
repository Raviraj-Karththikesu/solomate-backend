namespace Solo_Mate_backend.DTOs.Administration;

public sealed class AdminAuditPageDto
{
    public IReadOnlyList<AuditEventDto> Items { get; init; }
        = Array.Empty<AuditEventDto>();

    public int TotalCount { get; init; }

    public int Page { get; init; }

    public int PageSize { get; init; }
}